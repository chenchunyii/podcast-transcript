namespace Podcast.Services.Dtos
{
    public class TranscriptInputDto
    {
        public required string Text { get; set; } = "";
        public required IReadOnlyList<int> StartMs { get; set; }
    }
}