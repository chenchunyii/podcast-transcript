namespace Podcast.Services.Exceptions
{
    /// <summary>
    /// Gemini 有回應，但這一集的內容不能用（輸出不完整、JSON 解析失敗、SegmentNo 超出範圍）。
    /// 應記錄這一集失敗，再繼續下一集。
    /// </summary>
    public class SummaryContentException(string message, Exception? innerException = null)
        : Exception(message, innerException);
}
