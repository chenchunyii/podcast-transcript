namespace Podcast.Services.Dtos
{
    /// <summary>摘要通知需要的資料，排版由展示層負責。</summary>
    public class SummaryNotificationDto
    {
        public required string Title { get; set; }
        public required int? EpisodeNumber { get; set; }
        public required int? OffsetMs { get; set; }
        public required StoredSummaryDto Summary { get; set; }
    }
}
