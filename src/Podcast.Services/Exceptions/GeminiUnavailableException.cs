namespace Podcast.Services.Exceptions
{
    /// <summary>
    /// Gemini API 目前不能用（非 2xx、斷線、逾時）。
    /// 不是這一集的問題，應結束這一輪，不增加 Attempts。
    /// </summary>
    public class GeminiUnavailableException(string message, Exception? innerException = null)
        : Exception(message, innerException);
}
