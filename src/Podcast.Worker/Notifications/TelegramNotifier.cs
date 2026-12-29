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
        public async Task SendAsync(string text, CancellationToken ct)
        {

            try
            {
                string chatId = config["Telegram:ChatId"]
                    ?? throw new InvalidOperationException("找不到設定 Telegram:ChatId");

                string token = config["Telegram:BotToken"]
                    ?? throw new InvalidOperationException("找不到設定 Telegram:BotToken");

                text = Truncate(text);

                HttpClient http = httpFactory.CreateClient(HttpClientName);

                using HttpResponseMessage response = await http.PostAsJsonAsync(
                    $"https://api.telegram.org/bot{token}/sendMessage",
                    new { chat_id = chatId, text }, ct);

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