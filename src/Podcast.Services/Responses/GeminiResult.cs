namespace Podcast.Services.Responses
{
    public class GeminiResult
    {
        public string Text { get; set; } = "";
        public string Model { get; set; } = "";
        public int? InputTokens { get; set; }
        public int? OutputTokens { get; set; }
        public int? ThoughtTokens { get; set; }
    }
}