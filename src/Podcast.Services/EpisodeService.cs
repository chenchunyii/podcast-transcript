using Microsoft.EntityFrameworkCore;
using Podcast.Data;
using Podcast.Data.Enums;

namespace Podcast.Services
{
    public class EpisodeService
    {
        private readonly PodcastDbContext _db;

        public EpisodeService(PodcastDbContext db)
        {
            _db = db;
        }

        public async Task<PagedResult<EpisodeSummaryDto>> GetPageAsync(int page, int pageSize, CancellationToken ct)
        {
            int totalCount = await _db.Episodes.CountAsync(ct);
            int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

            // 超過總頁數就不查 DB；同時避免 page 極大時 (page - 1) * pageSize 溢位成負數
            if (page > totalPages)
            {
                return new PagedResult<EpisodeSummaryDto>
                {
                    Page = page,
                    PageSize = pageSize,
                    TotalCount = totalCount,
                    TotalPages = totalPages
                };
            }

            var data = await _db.Episodes
                .Select(r => new EpisodeSummaryDto
                {
                    Id = r.Id,
                    EpisodeNumber = r.EpisodeNumber,
                    Title = r.Title,
                    PubDate = r.PubDate,
                    DurationSec = r.DurationSec,
                    HasTranscript = r.SubtitleStatus == SubtitleStatus.Fetched
                })
                .OrderByDescending(r => r.PubDate)
                .ThenByDescending(r => r.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);

            return new PagedResult<EpisodeSummaryDto>
            {
                Items = data,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages
            };
        }

        public async Task<EpisodeDetailDto?> GetByIdAsync(long id, CancellationToken ct)
        {
            var episode = await _db.Episodes
                .Where(e => e.Id == id)
                .Select(e => new EpisodeDetailDto
                {
                    Id = e.Id,
                    EpisodeNumber = e.EpisodeNumber,
                    Title = e.Title,
                    PubDate = e.PubDate,
                    DurationSec = e.DurationSec,
                    AudioUrl = e.AudioUrl,
                    OffsetMs = e.OffsetMs,
                    HasTranscript = e.SubtitleStatus == SubtitleStatus.Fetched,
                })
                .FirstOrDefaultAsync(ct);
            if (episode is null) return null;
            if (episode.HasTranscript)
            {
                episode.Segments = await _db.Segments
                    .Where(s => s.EpisodeId == episode.Id)
                    .OrderBy(s => s.StartMs)
                    .ThenBy(s => s.Id)
                    .Select(s => new SegmentDto
                    {
                        Id = s.Id,
                        StartMs = s.StartMs,
                        EndMs = s.EndMs,
                        Text = s.Text
                    })
                    .ToListAsync(ct);
            }
            return episode;
        }
    }
}