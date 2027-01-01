using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Podcast.Services.Exceptions;
using Podcast.Services.Responses;

namespace Podcast.Services
{
    public class GeminiService(
        HttpClient http,
        IConfiguration config,
        ILogger<GeminiService> logger
    )
    {
        private const string ApiRevision = "2026-05-20";
        private const int MaxErrorBodyLength = 500;
        private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(10);

        // 送出和解析共用；schema 是 JsonNode，裡面的欄位名稱不會被轉換
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };

        private async Task<GeminiInteractionResponse> RequestAsync(
            HttpMethod method,
            string url,
            HttpContent? content,
            CancellationToken ct)
        {
            string apiKey = config["Gemini:ApiKey"]
                ?? throw new InvalidOperationException("找不到設定 Gemini:ApiKey");

            using HttpRequestMessage request = new(method, url) { Content = content };
            request.Headers.Add("x-goog-api-key", apiKey);
            request.Headers.Add("Api-Revision", ApiRevision);

            using HttpResponseMessage response = await SendAsync(request, ct);
            string responseBody = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                throw new GeminiUnavailableException(
                    $"Gemini 回應 HTTP {(int)response.StatusCode}：{Truncate(responseBody)}")
                {
                    IsTransient = IsTransientStatus(response.StatusCode)
                };
            }

            return DeserializeInteraction(responseBody);
        }

        public async Task<GeminiResult> GenerateJsonAsync(
            string systemInstruction,
            string input,
            JsonNode schema,
            CancellationToken ct)
        {
            string model = config["Gemini:Model"]
                ?? throw new InvalidOperationException("找不到設定 Gemini:Model");

            var body = new
            {
                Background = true,
                Model = model,
                Store = true,
                SystemInstruction = systemInstruction,
                Input = input,
                ResponseFormat = new
                {
                    Type = "text",
                    MimeType = "application/json",
                    Schema = schema
                }
            };

            GeminiInteractionResponse interaction = await RequestAsync(
                HttpMethod.Post, "interactions", JsonContent.Create(body, options: JsonOptions), ct);

            string id = interaction.Id
                ?? throw new GeminiUnavailableException("Gemini 沒有回傳 interaction id");

            long startedAt = Stopwatch.GetTimestamp();
            while (interaction.Status == "in_progress")
            {
                if (Stopwatch.GetElapsedTime(startedAt) > MaxWait)
                {
                    throw new GeminiUnavailableException($"等待 Gemini 超過 {MaxWait.TotalMinutes} 分鐘");
                }

                await Task.Delay(PollInterval, ct);

                try
                {
                    interaction = await RequestAsync(HttpMethod.Get, $"interactions/{id}", null, ct);
                }
                catch (GeminiUnavailableException ex) when (ex.IsTransient)
                {
                    // Gemini 可能還在背景執行，重新 POST 會浪費額度。
                    // interaction 仍是 in_progress，下一圈會用同一個 id 再查，直到超過 MaxWait
                    logger.LogWarning(ex, "查詢 Gemini interaction {InteractionId} 失敗，稍後再查", id);
                }
            }

            return ParseResult(interaction, model);
        }

        private GeminiResult ParseResult(GeminiInteractionResponse interaction, string requestedModel)
        {
            // 先記用量再檢查 status，輸出被截斷時才看得出 token 用在哪裡
            GeminiUsage usage = interaction.Usage ?? new GeminiUsage();
            logger.LogInformation(
                "Gemini 回應 {Status}，token 用量：輸入 {InputTokens}、輸出 {OutputTokens}、思考 {ThoughtTokens}",
                interaction.Status, usage.TotalInputTokens, usage.TotalOutputTokens, usage.TotalThoughtTokens);

            if (interaction.Status == "incomplete")
            {
                throw new SummaryContentException("Gemini 輸出不完整，可能達到 token 上限");
            }

            // 背景執行時，額度用完會先回 200，之後才變成 failed，不是這一集的問題
            if (interaction.Status != "completed")
            {
                throw new GeminiUnavailableException(
                    $"Gemini 執行失敗，status 為 {interaction.Status ?? "null"}：{Truncate(interaction.Errors?.ToString() ?? "")}");
            }

            // steps 裡還有 thought（思考過程），只取 model_output 的文字
            string text = string.Concat((interaction.Steps ?? [])
                .Where(step => step.Type == "model_output")
                .SelectMany(step => step.Content ?? [])
                .Where(content => content.Type == "text")
                .Select(content => content.Text));

            if (string.IsNullOrWhiteSpace(text))
            {
                throw new SummaryContentException("Gemini 回應中沒有輸出文字");
            }

            return new GeminiResult
            {
                Text = text,
                Model = interaction.Model ?? requestedModel,
                InputTokens = usage.TotalInputTokens,
                OutputTokens = usage.TotalOutputTokens,
                ThoughtTokens = usage.TotalThoughtTokens
            };
        }

        private static GeminiInteractionResponse DeserializeInteraction(string responseBody)
        {
            try
            {
                return JsonSerializer.Deserialize<GeminiInteractionResponse>(responseBody, JsonOptions)
                    ?? throw new GeminiUnavailableException("Gemini 回應是空的");
            }
            catch (JsonException ex)
            {
                throw new GeminiUnavailableException(
                    $"無法解析 Gemini 回應：{Truncate(responseBody)}", ex);
            }
        }

        private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            try
            {
                return await http.SendAsync(request, ct);
            }
            catch (HttpRequestException ex)
            {
                throw new GeminiUnavailableException("無法連線到 Gemini", ex) { IsTransient = true };
            }
            // 逾時和 Worker 關閉都會丟 OperationCanceledException，ct 沒有被取消才是逾時
            catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
            {
                throw new GeminiUnavailableException("Gemini 請求逾時", ex) { IsTransient = true };
            }
        }

        private static bool IsTransientStatus(HttpStatusCode statusCode) =>
            (int)statusCode is >= 500 or 408 or 429;

        private static string Truncate(string text) =>
            text.Length > MaxErrorBodyLength ? text[..MaxErrorBodyLength] : text;
    }
}