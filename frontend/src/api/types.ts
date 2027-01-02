// API 回傳的資料型別。
// 對應 repo 的 docs/api.md（API 規格）。規格有變動時只需要改這個檔案和 client.ts，頁面元件不用動。

export interface EpisodeSummary {
  id: number
  episodeNumber: number | null
  title: string
  /** UTC 時間的 ISO 8601 字串 */
  pubDate: string
  /** 秒。RSS 還沒到時為 null */
  durationSec: number | null
  /** 是否有逐字稿可看 */
  hasTranscript: boolean
}

export interface Segment {
  id: number
  startMs: number
  endMs: number
  text: string
}

export interface EpisodeDetail extends EpisodeSummary {
  /** null 表示音檔尚未上架 */
  audioUrl: string | null
  /** 音檔時間 − 字幕時間（毫秒），跳播與高亮時都要算進去。null 表示尚未校正，不能跳播與高亮；0 是確認沒有偏移 */
  offsetMs: number | null
  /** 依 startMs 由小到大排序 */
  segments: Segment[]
}

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/** RFC 9457 錯誤格式。前端只依賴 status 與 title。 */
export interface ProblemDetails {
  status: number
  title: string
  detail?: string
}
