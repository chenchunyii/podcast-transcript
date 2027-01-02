using System.Text.RegularExpressions;
using Podcast.Services.Dtos;

namespace Podcast.Worker.Notifications
{
    /// <summary>把摘要排成 Telegram 的 HTML 訊息。</summary>
    public static class SummaryMessageFormatter
    {
        /// <summary>Telegram 單則訊息的字數上限，HTML 標籤不計入。</summary>
        private const int MaxMessageLength = 4096;

        /// <summary>單一欄位的字數上限，確保一個區塊不會超過單則訊息的上限。正常的摘要不會碰到。</summary>
        private const int MaxFieldLength = 1000;
        private const string BlockSeparator = "\n\n";

        /// <summary>
        /// 排成兩則，依序送出即可：第一則是節目內容，第二則是 AI 的評論與待查證（都沒有項目時不產生）。
        /// 超過上限時再從項目之間切開，不會切在標籤中間。
        /// </summary>
        public static List<string> Format(SummaryNotificationDto notification, int maxLength = MaxMessageLength)
        {
            StoredSummaryDto summary = notification.Summary;
            string Time(int startMs) => FormatTime(startMs, notification.OffsetMs);

            List<string> episodeBlocks =
            [
                $"<b>{Escape(notification.Title)}</b>{BlockSeparator}{Escape(summary.Overview)}",
                .. BuildSection("📌", "重點", summary.KeyPoints,
                    (k, no) => FormatItem(no, k.Title, k.Detail, Time(k.StartMs))),
                .. BuildSection("🎙", "主持人觀點", summary.HostViews,
                    (h, no) => FormatItem(no, h.View, h.Reason, Time(h.StartMs)))
            ];

            List<string> reviewBlocks =
            [
                .. BuildSection("🤖", "AI 評論", summary.Commentary,
                    (c, no) => $"<b>{no}.</b> {Escape(c.Point)}{Time(c.StartMs)}"),
                .. BuildSection("🔍", "待查證", summary.ToVerify,
                    (v, no) => FormatItem(no, v.Claim, v.Reason, Time(v.StartMs)))
            ];

            // 第二則只標集數編號，避免重複長標題；解析不到編號時才用標題
            string episodeLabel = notification.EpisodeNumber is int number
                ? $"EP{number}"
                : Escape(notification.Title);

            return
            [
                .. MergeBlocks(episodeBlocks, maxLength),
                .. MergeBlocks(AddEpisodeLabel(reviewBlocks, episodeLabel), maxLength)
            ];
        }

        /// <summary>
        /// 一個項目一個區塊。區段名稱和第一個項目放在同一個區塊，才不會被切到不同則；
        /// 沒有項目時不會產生任何區塊。
        /// </summary>
        private static IEnumerable<string> BuildSection<T>(
            string icon,
            string name,
            IReadOnlyList<T> items,
            Func<T, int, string> formatItem) =>
            items.Select((item, index) => index == 0
                ? $"{icon} <b>{name}（{items.Count}）</b>{BlockSeparator}{formatItem(item, 1)}"
                : formatItem(item, index + 1));

        /// <summary>粗體標題加時間，說明放在引用區塊，用左側的色條和標題區分。</summary>
        private static string FormatItem(int no, string title, string detail, string time) =>
            $"<b>{no}. {Escape(title)}</b>{time}\n<blockquote>{Escape(detail)}</blockquote>";

        /// <summary>在一則訊息的第一行（區段名稱）後面加上集數。沒有區塊時維持空的，才不會只送標題。</summary>
        private static List<string> AddEpisodeLabel(List<string> blocks, string episodeLabel)
        {
            if (blocks.Count > 0)
            {
                int lineEnd = blocks[0].IndexOf('\n');
                blocks[0] = blocks[0].Insert(lineEnd, $"｜{episodeLabel}");
            }

            return blocks;
        }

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
                else if (VisibleLength(current) + BlockSeparator.Length + VisibleLength(block) <= maxLength)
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

        /// <summary>扣掉標籤的字數。內文的 &lt; 都已跳脫，剩下的 &lt;…&gt; 一定是標籤。</summary>
        private static int VisibleLength(string html) => Regex.Replace(html, "<[^>]+>", "").Length;

        /// <summary>
        /// 字幕時間轉成音檔時間，例如「12:34」，滿一小時為「1:02:34」（含前面的全形空格）。
        /// offset 為 null（尚未校正）時算不出音檔時間，回傳空字串，不顯示錯的時間。
        /// offset 可能是負的，結果小於 0 時當成 0。
        /// </summary>
        private static string FormatTime(int startMs, int? offsetMs)
        {
            if (offsetMs is not int offset)
            {
                return "";
            }

            TimeSpan time = TimeSpan.FromMilliseconds(Math.Max(0, startMs + offset));
            string text = time.ToString(time.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss");
            return $"　<code>{text}</code>";
        }

        /// <summary>跳脫 Telegram HTML 的特殊字元。先截斷再跳脫，才不會切在 &amp;amp; 這類字元中間。</summary>
        private static string Escape(string text)
        {
            text = text.Trim();

            if (text.Length > MaxFieldLength)
            {
                int end = char.IsHighSurrogate(text[MaxFieldLength - 1]) ? MaxFieldLength - 1 : MaxFieldLength;
                text = text[..end] + "…";
            }

            // & 要最先換，否則會把後面產生的 &lt; 再換一次
            return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }
}
