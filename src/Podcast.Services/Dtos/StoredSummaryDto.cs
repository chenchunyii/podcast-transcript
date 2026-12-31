namespace Podcast.Services.Dtos
{
    /// <summary>
    /// 存進 episode_summaries.content 的摘要格式。
    /// 和 SummaryContentDto 的差別是用 StartMs 取代 SegmentNo，因為重抓字幕後段落編號會對不上。
    /// StartMs 是字幕時間，跳播時要再加上 episodes.offset_ms。
    /// </summary>
    public class StoredSummaryDto
    {
        public required string Overview { get; set; }
        public required IReadOnlyList<StoredKeyPointDto> KeyPoints { get; set; }
        public required IReadOnlyList<StoredHostViewDto> HostViews { get; set; }
        public required IReadOnlyList<StoredCommentaryDto> Commentary { get; set; }
        public required IReadOnlyList<StoredToVerifyDto> ToVerify { get; set; }
    }

    /// <summary>節目介紹的事實與事件。</summary>
    public class StoredKeyPointDto
    {
        public required string Title { get; set; }
        public required string Detail { get; set; }
        public required int StartMs { get; set; }
    }

    /// <summary>主持人自己的主張與理由。</summary>
    public class StoredHostViewDto
    {
        public required string View { get; set; }
        public required string Reason { get; set; }
        public required int StartMs { get; set; }
    }

    /// <summary>AI 對論證品質的評論。</summary>
    public class StoredCommentaryDto
    {
        public required string Point { get; set; }
        public required int StartMs { get; set; }
    }

    /// <summary>影響結論、但無法確認的說法。</summary>
    public class StoredToVerifyDto
    {
        public required string Claim { get; set; }
        public required string Reason { get; set; }
        public required int StartMs { get; set; }
    }
}
