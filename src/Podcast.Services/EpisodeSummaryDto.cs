namespace Podcast.Services
{
    public class EpisodeSummaryDto
    {
        public long Id { get; set; }
        public int? EpisodeNumber { get; set; }
        public string Title { get; set; } = "";
        public DateTime PubDate { get; set; }
        public int? DurationSec { get; set; }
        public bool HasTranscript { get; set; }
    }
}