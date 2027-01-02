using Podcast.Services.Dtos;

namespace Podcast.Worker.Notifications
{
    /// <summary>把摘要排成 Telegram 的純文字訊息。</summary>
    public static class SummaryMessageFormatter
    {
        /// <summary>Telegram 單則訊息的字數上限。</summary>
        private const int MaxMessageLength = 4096;
        private const string BlockSeparator = "\n\n";

        /// <summary>
        /// 排成兩則，依序送出即可：第一則是節目內容，第二則是 AI 的評論與待查證（都沒有項目時不產生）。
        /// 超過上限時再從項目之間切開；單一項目就超過上限時會自成一則，由 TelegramNotifier 截斷。
        /// </summary>
        public static List<string> Format(SummaryNotificationDto notification, int maxLength = MaxMessageLength) =>
        [
            .. MergeBlocks(BuildEpisodeBlocks(notification), maxLength),
            .. MergeBlocks(BuildReviewBlocks(notification), maxLength)
        ];

        /// <summary>節目說了什麼：總結、重點、主持人觀點。</summary>
        private static List<string> BuildEpisodeBlocks(SummaryNotificationDto notification)
        {
            StoredSummaryDto summary = notification.Summary;
            string TimeLabel(int startMs) => FormatTimeLabel(startMs, notification.OffsetMs);

            return
            [
                notification.Title + BlockSeparator + summary.Overview,
                .. BuildSection("重點", summary.KeyPoints,
                    k => $"{TimeLabel(k.StartMs)}{k.Title}\n{k.Detail}"),
                .. BuildSection("主持人觀點", summary.HostViews,
                    h => $"{TimeLabel(h.StartMs)}{h.View}\n理由：{h.Reason}")
            ];
        }

        /// <summary>AI 怎麼看：評論、待查證。</summary>
        private static List<string> BuildReviewBlocks(SummaryNotificationDto notification)
        {
            StoredSummaryDto summary = notification.Summary;
            string TimeLabel(int startMs) => FormatTimeLabel(startMs, notification.OffsetMs);

            List<string> blocks =
            [
                .. BuildSection("AI 評論", summary.Commentary,
                    c => $"{TimeLabel(c.StartMs)}{c.Point}"),
                .. BuildSection("待查證", summary.ToVerify,
                    v => $"{TimeLabel(v.StartMs)}{v.Claim}\n原因：{v.Reason}")
            ];

            // 標題併進第一個區塊，才不會單獨成為一則；沒有任何項目時也不會只送標題
            if (blocks.Count > 0)
            {
                blocks[0] = notification.Title + BlockSeparator + blocks[0];
            }

            return blocks;
        }

        /// <summary>
        /// 一個項目一個區塊。區段名稱和第一個項目放在同一個區塊，才不會被切到不同則；
        /// 沒有項目時不會產生任何區塊。
        /// </summary>
        private static IEnumerable<string> BuildSection<T>(
            string name,
            IReadOnlyList<T> items,
            Func<T, string> formatItem) =>
            items.Select((item, index) => index == 0
                ? $"【{name}】\n{formatItem(item)}"
                : formatItem(item));

        private static List<string> MergeBlocks(List<string> blocks, int maxLength)
        {
            List<string> messages = [];
            string current = "";

            foreach (string block in blocks)
            {
                if (current.Length == 0)
                {
                    current = block;
                }
                else if (current.Length + BlockSeparator.Length + block.Length <= maxLength)
                {
                    current += BlockSeparator + block;
                }
                else
                {
                    messages.Add(current);
                    current = block;
                }
            }

            // 迴圈只在換下一則時收進結果，最後一則要另外收
            if (current.Length > 0)
            {
                messages.Add(current);
            }

            return messages;
        }

        /// <summary>
        /// 字幕時間轉成音檔時間的標籤，例如「[00:12:34] 」（含結尾空格）。
        /// offset 為 null（尚未校正）時算不出音檔時間，回傳空字串，不顯示錯的時間。
        /// offset 可能是負的，結果小於 0 時當成 0。
        /// </summary>
        private static string FormatTimeLabel(int startMs, int? offsetMs) =>
            offsetMs is int offset
                ? $"[{TimeSpan.FromMilliseconds(Math.Max(0, startMs + offset)):hh\\:mm\\:ss}] "
                : "";
    }
}
