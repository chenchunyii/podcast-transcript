namespace Podcast.Services
{
    public class SegmentDto
    {
        public long Id { get; set; }
        public int StartMs { get; set; }
        public int EndMs { get; set; }
        public string Text { get; set; } = "";
    }
}
