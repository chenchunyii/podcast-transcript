using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Podcast.Data;
using Podcast.Data.Entities;
using Podcast.Data.Enums;
using Podcast.Services.Dtos;
using Podcast.Services.Exceptions;
using Podcast.Services.Responses;

namespace Podcast.Services
{
    public class SummaryService
    {
        private readonly PodcastDbContext _db;
        private const int MaxAttempts = 5;
        private const int MaxErrorLength = 1000;

        // Gemini 輸出和存檔格式都是 camelCase，讀寫共用
        private static readonly JsonSerializerOptions ContentJsonOptions = new(JsonSerializerDefaults.Web)
        {
            // 不可為 null 的欄位收到 null 時丟 JsonException
            RespectNullableAnnotations = true,
            // 保留中文，不轉成 \uXXXX
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public SummaryService(PodcastDbContext db)
        {
            _db = db;
        }

        public async Task SaveSuccessAsync(
            long episodeId,
            string content,
            GeminiResult result,
            int promptVersion,
            CancellationToken ct)
        {
            EpisodeSummary? summary = await _db.EpisodeSummaries
                .SingleOrDefaultAsync(s => s.EpisodeId == episodeId, ct);

            if (summary is null)
            {
                summary = new EpisodeSummary { EpisodeId = episodeId };
                _db.EpisodeSummaries.Add(summary);
            }

            summary.SummaryStatus = SummaryStatus.Success;
            summary.Content = content;
            summary.Model = result.Model;
            summary.PromptVersion = promptVersion;
            summary.InputTokens = result.InputTokens;
            summary.OutputTokens = result.OutputTokens;
            summary.ThoughtTokens = result.ThoughtTokens;
            summary.Error = null;

            await _db.SaveChangesAsync(ct);
        }

        public async Task RecordFailureAsync(
            long episodeId,
            string message,
            CancellationToken ct)
        {
            EpisodeSummary? summary = await _db.EpisodeSummaries
                .SingleOrDefaultAsync(s => s.EpisodeId == episodeId, ct);

            if (summary is null)
            {
                summary = new EpisodeSummary { EpisodeId = episodeId };
                _db.EpisodeSummaries.Add(summary);
            }

            summary.Attempts += 1;

            summary.SummaryStatus = summary.Attempts >= MaxAttempts
                ? SummaryStatus.Failed
                : SummaryStatus.Pending;

            summary.Error = message.Length > MaxErrorLength ? message[..MaxErrorLength] : message;

            await _db.SaveChangesAsync(ct);
        }

        /// <summary>
        /// 組出給 AI 的逐字稿，一段一行，開頭加上從 1 開始的編號。
        /// 編號 n 的開始時間是回傳值的 StartMs[n - 1]。
        /// </summary>
        public async Task<TranscriptInputDto> BuildTranscriptAsync(long episodeId, CancellationToken ct)
        {
            var segments = await _db.Segments
                .Where(s => s.EpisodeId == episodeId)
                .OrderBy(s => s.StartMs)
                .ThenBy(s => s.Id)
                .Select(s => new { s.StartMs, s.Text })
                .ToListAsync(ct);

            if (segments.Count == 0)
            {
                throw new InvalidOperationException($"集數 {episodeId} 沒有任何逐字稿段落");
            }

            string text = string.Join('\n',
                            segments.Select((s, i) => $"[{i + 1}] {s.Text.ReplaceLineEndings(" ")}"));

            return new TranscriptInputDto
            {
                Text = text,
                StartMs = segments.Select(s => s.StartMs).ToList()
            };
        }

        /// <summary>
        /// 檢查 Gemini 輸出的摘要，把 SegmentNo 換成開始時間，回傳要存進 content 的 JSON。
        /// startMs 是 BuildTranscriptAsync 回傳的 StartMs。
        /// </summary>
        /// <exception cref="SummaryContentException">JSON 解析失敗或 SegmentNo 超出範圍。</exception>
        public static string BuildContent(string geminiText, IReadOnlyList<int> startMs)
        {
            SummaryContentDto summary = DeserializeSummary(geminiText);

            StoredSummaryDto stored = new()
            {
                Overview = summary.Overview,
                KeyPoints = summary.KeyPoints
                    .Select(k => new StoredKeyPointDto
                    {
                        Title = k.Title,
                        Detail = k.Detail,
                        StartMs = ToStartMs(k.SegmentNo, startMs)
                    })
                    .ToList(),
                HostViews = summary.HostViews
                    .Select(h => new StoredHostViewDto
                    {
                        View = h.View,
                        Reason = h.Reason,
                        StartMs = ToStartMs(h.SegmentNo, startMs)
                    })
                    .ToList(),
                Commentary = summary.Commentary
                    .Select(c => new StoredCommentaryDto
                    {
                        Point = c.Point,
                        StartMs = ToStartMs(c.SegmentNo, startMs)
                    })
                    .ToList(),
                ToVerify = summary.ToVerify
                    .Select(v => new StoredToVerifyDto
                    {
                        Claim = v.Claim,
                        Reason = v.Reason,
                        StartMs = ToStartMs(v.SegmentNo, startMs)
                    })
                    .ToList()
            };

            return JsonSerializer.Serialize(stored, ContentJsonOptions);
        }

        private static SummaryContentDto DeserializeSummary(string geminiText)
        {
            try
            {
                return JsonSerializer.Deserialize<SummaryContentDto>(geminiText, ContentJsonOptions)
                    ?? throw new SummaryContentException("摘要 JSON 是 null");
            }
            catch (JsonException ex)
            {
                throw new SummaryContentException($"摘要 JSON 解析失敗：{ex.Message}", ex);
            }
        }

        private static int ToStartMs(int segmentNo, IReadOnlyList<int> startMs)
        {
            if (segmentNo < 1 || segmentNo > startMs.Count)
            {
                throw new SummaryContentException(
                    $"SegmentNo {segmentNo} 超出範圍 1～{startMs.Count}");
            }

            return startMs[segmentNo - 1];
        }

        public async Task<List<long>> GetPendingEpisodeIdsAsync(DateTime since, CancellationToken ct)
        {
            return await _db.Episodes
                .Where(e =>
                    e.SubtitleStatus == SubtitleStatus.Fetched &&
                    e.PubDate >= since)
                .Where(e => !_db.EpisodeSummaries.Any(
                    s => s.EpisodeId == e.Id &&
                    s.SummaryStatus != SummaryStatus.Pending))
                .OrderByDescending(e => e.PubDate)
                .Select(e => e.Id)
                .ToListAsync(ct);
        }

        /// <summary>
        /// 取得通知要用的集數標題、時間偏移與摘要。還沒有成功的摘要時回傳 null。
        /// </summary>
        public async Task<SummaryNotificationDto?> GetNotificationAsync(long episodeId, CancellationToken ct)
        {
            var row = await (
                from s in _db.EpisodeSummaries
                join e in _db.Episodes on s.EpisodeId equals e.Id
                where s.EpisodeId == episodeId
                    && s.SummaryStatus == SummaryStatus.Success
                    && s.Content != null
                select new { e.Title, e.EpisodeNumber, e.OffsetMs, s.Content })
                .SingleOrDefaultAsync(ct);

            if (row is null)
            {
                return null;
            }

            // content 是 BuildContent 產生的，解析失敗代表資料或程式有問題，直接讓例外往外傳
            StoredSummaryDto summary = JsonSerializer.Deserialize<StoredSummaryDto>(row.Content, ContentJsonOptions)
                ?? throw new InvalidOperationException($"集數 {episodeId} 的摘要 content 是 null");

            return new SummaryNotificationDto
            {
                Title = row.Title,
                EpisodeNumber = row.EpisodeNumber,
                OffsetMs = row.OffsetMs,
                Summary = summary
            };
        }
    }
}