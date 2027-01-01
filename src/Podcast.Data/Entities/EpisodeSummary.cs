using System.ComponentModel.DataAnnotations;
using Podcast.Data.Enums;
using Podcast.Data.Interfaces;

namespace Podcast.Data.Entities
{
    public class EpisodeSummary : IHasTimestamps
    {
        public long Id { get; set; }
        public long EpisodeId { get; set; }
        public SummaryStatus SummaryStatus { get; set; }
        [MaxLength(100)]
        public string Model { get; set; } = "";
        public string? Content { get; set; }
        [MaxLength(1000)]
        public string? Error { get; set; }
        public int Attempts { get; set; }
        public int PromptVersion { get; set; }
        public DateTime? NotifiedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public int? InputTokens { get; set; }
        public int? OutputTokens { get; set; }
        public int? ThoughtTokens { get; set; }
    }
}