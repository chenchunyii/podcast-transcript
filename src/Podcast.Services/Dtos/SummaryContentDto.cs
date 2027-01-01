namespace Podcast.Services.Dtos
{
    /// <summary>
    /// AI API 回傳的整集摘要
    /// </summary>
    public class SummaryContentDto
    {
        public required string Overview { get; set; }
        public required IReadOnlyList<KeyPointDto> KeyPoints { get; set; }
        public required IReadOnlyList<HostViewDto> HostViews { get; set; }
        public required IReadOnlyList<CommentaryDto> Commentary { get; set; }
        public required IReadOnlyList<ToVerifyDto> ToVerify { get; set; }
    }

    /// <summary>節目介紹的事實與事件。</summary>
    public class KeyPointDto
    {
        public required string Title { get; set; }
        public required string Detail { get; set; }
        public required int SegmentNo { get; set; }
    }

    /// <summary>主持人自己的主張與理由。</summary>
    public class HostViewDto
    {
        public required string View { get; set; }
        public required string Reason { get; set; }
        public required int SegmentNo { get; set; }
    }

    /// <summary>AI 對論證品質的評論。</summary>
    public class CommentaryDto
    {
        public required string Point { get; set; }
        public required int SegmentNo { get; set; }
    }

    /// <summary>影響結論、但無法確認的說法。</summary>
    public class ToVerifyDto
    {
        public required string Claim { get; set; }
        public required string Reason { get; set; }
        public required int SegmentNo { get; set; }
    }
}
