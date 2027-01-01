namespace Podcast.Data.Enums
{
    /// <summary>
    /// AI 摘要的狀態
    /// </summary>
    public enum SummaryStatus
    {
        /// <summary>
        /// 尚未成功，包含失敗未滿 5 次、等待重試
        /// </summary>
        Pending = 0,

        /// <summary>
        /// 成功執行並且得到 AI 摘要
        /// </summary>
        Success = 1,

        /// <summary>
        /// 失敗滿 5 次則需要人工處理
        /// </summary>
        Failed = 2
    }
}