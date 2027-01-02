using Podcast.Services;
using Podcast.Services.Dtos;
using Podcast.Services.Exceptions;
using Podcast.Services.Responses;
using Podcast.Worker.Notifications;

namespace Podcast.Worker.Jobs
{
    public class SummaryJob
    (
        IConfiguration config,
        IServiceScopeFactory serviceScopeFactory,
        ILogger<SummaryJob> logger,
        TimeProvider timeProvider,
        TelegramNotifier telegramNotifier) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken ct)
        {
            using PeriodicTimer timer = new(TimeSpan.FromHours(1));
            if (string.IsNullOrWhiteSpace(config["Gemini:ApiKey"]))
            {
                throw new InvalidOperationException("找不到設定 Gemini:ApiKey");
            }

            do
            {
                DateTime since = timeProvider.GetUtcNow().UtcDateTime.AddDays(-7);

                try
                {
                    await using AsyncServiceScope scope = serviceScopeFactory.CreateAsyncScope();
                    var service = scope.ServiceProvider.GetRequiredService<SummaryService>();
                    List<long> ids = await service.GetPendingEpisodeIdsAsync(since, ct);

                    foreach (long id in ids)
                    {
                        // 每集一個 scope；放在 try 外面，catch 才能用同一個 SummaryService 記錄失敗
                        await using AsyncServiceScope episodeScope = serviceScopeFactory.CreateAsyncScope();
                        var summaryService = episodeScope.ServiceProvider.GetRequiredService<SummaryService>();
                        var gemini = episodeScope.ServiceProvider.GetRequiredService<GeminiService>();

                        try
                        {
                            TranscriptInputDto transcript = await summaryService.BuildTranscriptAsync(id, ct);
                            logger.LogInformation("集數 {Id} 開始產生摘要，逐字稿共 {Count} 段，長度 {Length}",
                                id, transcript.StartMs.Count, transcript.Text.Length);

                            GeminiResult result = await gemini.GenerateJsonAsync(
                                SummaryPrompt.SystemInstruction, transcript.Text, SummaryPrompt.Schema, ct);

                            string content = SummaryService.BuildContent(result.Text, transcript.StartMs);

                            await summaryService.SaveSuccessAsync(
                                id, content, result, SummaryPrompt.Version, ct);
                            logger.LogInformation("集數 {Id} 摘要完成", id);

                            SummaryNotificationDto? notification = await summaryService.GetNotificationAsync(id, ct);
                            if (notification is null)
                            {
                                logger.LogWarning("集數 {Id} 找不到剛存檔的摘要，不送通知", id);
                                continue;
                            }

                            // 依序送出，訊息順序才不會亂；只有第一則會響鈴
                            List<string> messages = SummaryMessageFormatter.Format(notification);
                            for (int i = 0; i < messages.Count; i++)
                            {
                                await telegramNotifier.SendHtmlAsync(messages[i], silent: i > 0, ct);
                            }
                        }
                        catch (SummaryContentException ex)
                        {
                            // 這一集的內容有問題：計入失敗次數，繼續下一集
                            logger.LogWarning(ex, "集數 {Id} 的摘要內容不能用", id);
                            await summaryService.RecordFailureAsync(id, ex.Message, ct);
                        }
                        catch (GeminiUnavailableException ex)
                        {
                            // 不是這一集的問題，換下一集也會失敗：不計次數，結束這一輪
                            logger.LogWarning(ex, "Gemini 目前不能用，結束這一輪，等待下次排程");
                            break;
                        }
                        catch (Exception ex) when (!ct.IsCancellationRequested)
                        {
                            logger.LogError(ex, "集數 {Id} 摘要失敗", id);
                        }
                    }
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    logger.LogError(ex, "摘要失敗，等待下次排程");
                }
            }
            while (await timer.WaitForNextTickAsync(ct));
        }
    }
}