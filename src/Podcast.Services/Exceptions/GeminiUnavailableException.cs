namespace Podcast.Services.Exceptions
{
    /// <summary>
    /// Gemini API 目前不能用（非 2xx、斷線、逾時）。
    /// 不是這一集的問題，應結束這一輪，不增加 Attempts。
    /// </summary>
    public class GeminiUnavailableException(string message, Exception? innerException = null)
        : Exception(message, innerException)
    {
        /// <summary>
        /// 暫時性問題（斷線、逾時、5xx、408、429），輪詢時可以用同一個 id 再查一次。
        /// 預設 false，漏標時只會少重試。
        /// </summary>
        public bool IsTransient { get; init; }
    }
}
