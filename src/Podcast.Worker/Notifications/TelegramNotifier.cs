using System.Net.Http.Json;

namespace Podcast.Worker.Notifications
{
    public class TelegramNotifier
    (
        ILogger<TelegramNotifier> logger,
        IHttpClientFactory httpFactory,
        IConfiguration config
    )
    {
        public const string HttpClientName = "Telegram";

        /// <summary>送出純文字訊息，超過上限會截斷。</summary>
        public Task SendAsync(string text, CancellationToken ct) =>
            PostAsync(new Dictionary<string, object> { ["text"] = Truncate(text) }, ct);

        /// <summary>
        /// 送出 HTML 格式的訊息。不會截斷，因為可能切在標籤中間而被 Telegram 拒收，
        /// 呼叫端要自己確保長度不超過上限，並跳脫內文的特殊字元。
        /// </summary>
        public Task SendHtmlAsync(string html, bool silent, CancellationToken ct) =>
            PostAsync(new Dictionary<string, object>
            {
                ["text"] = html,
                ["parse_mode"] = "HTML",
                ["disable_notification"] = silent,
                ["link_preview_options"] = new { is_disabled = true }
            }, ct);

        private async Task PostAsync(Dictionary<string, object> payload, CancellationToken ct)
        {
            try
            {
                string chatId = config["Telegram:ChatId"]
                    ?? throw new InvalidOperationException("找不到設定 Telegram:ChatId");

                string token = config["Telegram:BotToken"]
                    ?? throw new InvalidOperationException("找不到設定 Telegram:BotToken");

                payload["chat_id"] = chatId;

                HttpClient http = httpFactory.CreateClient(HttpClientName);

                using HttpResponseMessage response = await http.PostAsJsonAsync(
                    $"https://api.telegram.org/bot{token}/sendMessage",
                    payload, ct);

                if (!response.IsSuccessStatusCode)
                {
                    string body = await response.Content.ReadAsStringAsync(ct);
                    logger.LogError("Telegram 回應 {StatusCode}：{Body}", (int)response.StatusCode, body);
                    return;
                }
                logger.LogInformation("Telegram 通知已送出");
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "訊息傳送 Telegram 失敗");
            }
        }

        private static string Truncate(string text, int max = 4096)
        {
            const string suffix = "…（已截斷）";

            if (text.Length <= max)
            {
                return text;
            }

            int end = max - suffix.Length;
            if (char.IsHighSurrogate(text[end - 1]))
            {
                end--;
            }

            return text[..end] + suffix;
        }
    }
}