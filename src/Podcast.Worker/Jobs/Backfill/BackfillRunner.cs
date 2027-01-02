using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Podcast.Data;
using Podcast.Data.Entities;
using Podcast.Data.Enums;
using Podcast.Worker.Subtitles;
using Podcast.Worker.YtDlp;

namespace Podcast.Worker.Jobs.Backfill
{
    /// <summary>
    /// 匯入指定年份的舊集數與逐字稿，跑一次就結束。可重複執行：DB 已有的集數會跳過。
    /// </summary>
    public class BackfillRunner(
        IDbContextFactory<PodcastDbContext> dbFactory,
        IHttpClientFactory httpFactory,
        YtDlpClient ytDlp,
        TranscriptWriter writer,
        TimeProvider timeProvider,
        IConfiguration config,
        ILogger<BackfillRunner> logger)
    {
        /// <summary>每集之間的間隔，避免被 YouTube 擋。</summary>
        private static readonly TimeSpan DelayBetweenEpisodes = TimeSpan.FromSeconds(30);

        /// <summary>年份以台灣時間為準。台灣沒有日光節約時間，固定 +8 即可。</summary>
        private static readonly TimeSpan TaiwanOffset = TimeSpan.FromHours(8);

        private sealed record Target(RssSyncJob.RssItem Rss, string YoutubeId);

        /// <param name="limit">最多處理幾集；null 表示整年。</param>
        /// <returns>true：全部處理完且沒有失敗。false：有集數失敗，或被 YouTube 擋而提早停止。</returns>
        public async Task<bool> RunAsync(int year, int? limit, CancellationToken ct)
        {
            logger.LogInformation("Backfill 開始：{Year} 年，上限 {Limit}", year, limit?.ToString() ?? "無（整年）");

            List<Target> targets = await FindTargetsAsync(year, ct);
            if (limit is int max)
            {
                targets = [.. targets.Take(max)];
            }
            logger.LogInformation("這次要處理 {Count} 集", targets.Count);

            int imported = 0, noSubtitle = 0, failed = 0;
            bool blocked = false;
            try
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    if (i > 0)
                    {
                        await Task.Delay(DelayBetweenEpisodes, ct);
                    }

                    Target target = targets[i];
                    try
                    {
                        bool hasSubtitle = await ImportAsync(target, ct);
                        if (hasSubtitle)
                        {
                            imported++;
                        }
                        else
                        {
                            noSubtitle++;
                        }

                        logger.LogInformation("[{Current}/{Total}] {Result}：{Title}（{YoutubeId}）",
                            i + 1, targets.Count, hasSubtitle ? "已匯入" : "沒有字幕", target.Rss.Title, target.YoutubeId);
                    }
                    catch (YtDlpBlockedException ex)
                    {
                        // 問題出在連線，不是這一集；繼續試只會被擋更久
                        logger.LogError(ex, "被 YouTube 限流或要求驗證，停止匯入");
                        blocked = true;
                        break;
                    }
                    catch (Exception ex) when (!ct.IsCancellationRequested)
                    {
                        failed++;
                        logger.LogError(ex, "[{Current}/{Total}] 失敗：{Title}（{YoutubeId}）",
                            i + 1, targets.Count, target.Rss.Title, target.YoutubeId);
                    }
                }
            }
            finally
            {
                // 放在 finally：按 Ctrl+C 中斷時也看得到做到哪裡
                logger.LogInformation(
                    "Backfill 結束：成功 {Imported}、無字幕 {NoSubtitle}、失敗 {Failed}、未處理 {Remaining}",
                    imported, noSubtitle, failed, targets.Count - imported - noSubtitle - failed);
            }

            return !blocked && failed == 0;
        }

        /// <summary>找出該年份有 RSS 音檔、比對得到影片，而且 DB 還沒有的集數，由新到舊。</summary>
        private async Task<List<Target>> FindTargetsAsync(int year, CancellationToken ct)
        {
            List<RssSyncJob.RssItem> items = await FetchRssItemsAsync(year, ct);
            Dictionary<string, string> videoIdByTitle = await ListVideoIdsByTitleAsync(ct);

            await using PodcastDbContext db = await dbFactory.CreateDbContextAsync(ct);
            var existing = await db.Episodes
                .Select(e => new { e.YoutubeId, e.SoundonGuid })
                .ToListAsync(ct);
            HashSet<string> existingYoutubeIds = [.. existing.Select(e => e.YoutubeId)];
            HashSet<string> existingGuids = [.. existing.Select(e => e.SoundonGuid).OfType<string>()];

            List<Target> targets = [];
            int skipped = 0, unmatched = 0;
            foreach (RssSyncJob.RssItem item in items)
            {
                // 兩個欄位都是 UNIQUE，任何一個已存在都不能再新增
                if (existingGuids.Contains(item.Guid))
                {
                    skipped++;
                    continue;
                }

                // 用 Remove 而不是查詢：一支影片只能對應一筆 RSS
                if (!videoIdByTitle.Remove(RssSyncJob.NormalizeTitle(item.Title), out string? youtubeId))
                {
                    unmatched++;
                    logger.LogWarning("比對不到影片：{Title}（{Guid}）", item.Title, item.Guid);
                    continue;
                }

                if (existingYoutubeIds.Contains(youtubeId))
                {
                    skipped++;
                    continue;
                }

                targets.Add(new Target(item, youtubeId));
            }

            logger.LogInformation("{Year} 年 RSS 共 {Total} 集：待匯入 {Targets}、DB 已有 {Skipped}、比對不到 {Unmatched}",
                year, items.Count, targets.Count, skipped, unmatched);
            return targets;
        }

        private async Task<List<RssSyncJob.RssItem>> FetchRssItemsAsync(int year, CancellationToken ct)
        {
            string feedUrl = config["Rss:FeedUrl"]
                ?? throw new InvalidOperationException("找不到設定 Rss:FeedUrl，請確認 appsettings.json。");

            HttpClient http = httpFactory.CreateClient(RssSyncJob.HttpClientName);
            await using Stream stream = await http.GetStreamAsync(feedUrl, ct);
            XDocument doc = await XDocument.LoadAsync(stream, LoadOptions.None, ct);

            return [.. doc.Descendants("item")
                .Select(RssSyncJob.TryParseItem)
                .OfType<RssSyncJob.RssItem>()
                .Where(x => x.PubDate?.ToOffset(TaiwanOffset).Year == year)
                .OrderByDescending(x => x.PubDate)];
        }

        /// <summary>key 是正規化後的標題，value 是 YouTube 影片 ID。</summary>
        private async Task<Dictionary<string, string>> ListVideoIdsByTitleAsync(CancellationToken ct)
        {
            string channelUrl = config["YouTube:ChannelUrl"]?.TrimEnd('/')
                ?? throw new InvalidOperationException("找不到設定 YouTube:ChannelUrl，請確認 appsettings.json。");

            Dictionary<string, string> result = [];
            // 直播在 /streams，少數錄播的集數在 /videos
            foreach (string tab in (string[])["streams", "videos"])
            {
                IReadOnlyList<YtDlpClient.VideoListItem> videos =
                    await ytDlp.ListVideosAsync($"{channelUrl}/{tab}", count: null, ct);
                logger.LogInformation("/{Tab} 共 {Count} 支影片", tab, videos.Count);

                foreach (YtDlpClient.VideoListItem video in videos)
                {
                    if (video.Availability is not null && YouTubeSyncJob.SkippedAvailability.Contains(video.Availability))
                    {
                        continue;
                    }

                    if (!result.TryAdd(RssSyncJob.NormalizeTitle(video.Title), video.Id))
                    {
                        logger.LogWarning("影片標題重複，只採用先出現的：{Title}（略過 {YoutubeId}）", video.Title, video.Id);
                    }
                }
            }

            return result;
        }

        /// <returns>true：已寫入逐字稿。false：影片沒有上傳字幕，集數改為等待轉錄。</returns>
        private async Task<bool> ImportAsync(Target target, CancellationToken ct)
        {
            // 下載與解析都成功才寫 DB：失敗時 DB 沒有這一集，重跑就會再試
            (DateTime pubDateUtc, IReadOnlyList<SubtitleLine>? lines) = await DownloadAsync(target.YoutubeId, ct);

            Episode episode = new()
            {
                YoutubeId = target.YoutubeId,
                SoundonGuid = target.Rss.Guid,
                Title = target.Rss.Title,
                EpisodeNumber = RssSyncJob.ParseEpisodeNumber(target.Rss.Title),
                PubDate = pubDateUtc,
                DurationSec = target.Rss.DurationSec,
                AudioUrl = target.Rss.AudioUrl,
                // 不能用 WaitingSubtitle：常駐的 SubtitleFetchJob 會撿走，並寫入 41 秒的 offset
                SubtitleStatus = SubtitleStatus.NeedsTranscription,
                SubtitleUpdatedAt = timeProvider.GetUtcNow().UtcDateTime
            };

            await using (PodcastDbContext db = await dbFactory.CreateDbContextAsync(ct))
            {
                _ = db.Episodes.Add(episode);
                _ = await db.SaveChangesAsync(ct);
            }

            if (lines is null)
            {
                return false;
            }

            try
            {
                // 舊集數的 offset 之後統一校正，先存 null
                _ = await writer.ReplaceAsync(episode.Id, lines, Source.YouTube, model: null, offsetMs: null, ct);
            }
            catch
            {
                // 集數已經存進 DB，重跑會跳過它，所以要留下 id 讓人處理
                logger.LogError("集數 {Id} 已建立，但逐字稿沒有寫入；請刪除這筆 episode 後重跑", episode.Id);
                throw;
            }

            return true;
        }

        private async Task<(DateTime PubDateUtc, IReadOnlyList<SubtitleLine>? Lines)> DownloadAsync(
            string youtubeId, CancellationToken ct)
        {
            DirectoryInfo dir = Directory.CreateTempSubdirectory("podcast-backfill-");
            try
            {
                YtDlpClient.SubtitleDownload download =
                    await ytDlp.DownloadSubtitleWithDateAsync(youtubeId, dir.FullName, ct);

                // 不拿 RSS 的時間代替：pub_date 的定義是 YouTube 上架時間
                DateTime pubDateUtc = download.PubDateUtc
                    ?? throw new InvalidOperationException($"拿不到影片的上架時間：{youtubeId}");

                if (download.SubtitlePath is null)
                {
                    return (pubDateUtc, null);
                }

                await using FileStream stream = File.OpenRead(download.SubtitlePath);
                return (pubDateUtc, await Json3Parser.ParseAsync(stream, ct));
            }
            finally
            {
                dir.Delete(recursive: true);
            }
        }
    }
}
