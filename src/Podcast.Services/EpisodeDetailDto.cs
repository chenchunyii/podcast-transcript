namespace Podcast.Services
{
    public class EpisodeDetailDto
    {
        public long Id { get; set; }
        public int? EpisodeNumber { get; set; }
        public string Title { get; set; } = "";
        public DateTime PubDate { get; set; }
        public int? DurationSec { get; set; }
        public string? AudioUrl { get; set; }
        public int? OffsetMs { get; set; }
        public bool HasTranscript { get; set; }
        public IReadOnlyList<SegmentDto> Segments { get; set; } = [];
    }

}
