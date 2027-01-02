# API 規格（第一階段）

> 狀態：**草案**，等使用者確認後改成「定案」。前端可以先依此開發。

## 通則

- Base path：`/api`（nginx 同源反向代理，不設 CORS）。
- JSON 欄位一律 **camelCase**（ASP.NET Core 預設）。
- 時間一律 **UTC、ISO 8601、結尾帶 `Z`**，例如 `"2026-12-01T04:00:00Z"`。前端負責轉成 Asia/Taipei 顯示。
- 時間長度、時間點一律用**整數**：秒（`durationSec`）或毫秒（`startMs`、`endMs`、`offsetMs`）。
- 錯誤回應一律為 RFC 9457 **ProblemDetails**，`Content-Type: application/problem+json`。
- 回應有 gzip（在 nginx 開啟）。

## GET /api/episodes

集數列表，依 `pubDate` 由新到舊（同時間再依 `id` 由大到小，確保分頁穩定）。

### Query 參數

| 參數 | 型別 | 預設 | 限制 |
|---|---|---|---|
| `page` | int | `1` | `>= 1` |
| `pageSize` | int | `20` | `1`–`100` |

超出限制 → `400`（見「錯誤格式」），不自動夾到範圍內，讓呼叫端的錯誤能被發現。

`page` 超過總頁數 → `200`，`items` 為空陣列。

### 回應 200

```json
{
  "items": [
    {
      "id": 412,
      "episodeNumber": 360,
      "title": "EP360 ...",
      "pubDate": "2026-12-01T04:00:00Z",
      "durationSec": 3725,
      "hasTranscript": true
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 412,
  "totalPages": 21
}
```

| 欄位 | 型別 | 說明 |
|---|---|---|
| `id` | int | 集數頁路由用 `/episode/{id}` |
| `episodeNumber` | int \| null | 從標題解析不到時為 `null` |
| `title` | string | |
| `pubDate` | string（ISO 8601 UTC） | YouTube 上架時間 |
| `durationSec` | int \| null | 秒。RSS 還沒到時為 `null` |
| `hasTranscript` | bool | 是否有逐字稿可看，等同 `subtitle_status = Fetched`（不對外暴露內部的狀態機） |

## GET /api/episodes/{id}

`id` 為正整數。

### 回應 200

```json
{
  "id": 412,
  "episodeNumber": 360,
  "title": "EP360 ...",
  "pubDate": "2026-12-01T04:00:00Z",
  "durationSec": 3725,
  "audioUrl": "https://track.fstry.me/...",
  "offsetMs": 41000,
  "hasTranscript": true,
  "segments": [
    { "id": 98001, "startMs": 0, "endMs": 3200, "text": "..." },
    { "id": 98002, "startMs": 3200, "endMs": 6100, "text": "..." }
  ]
}
```

| 欄位 | 型別 | 說明 |
|---|---|---|
| `audioUrl` | string \| null | 直接給 `<audio src>`，從 SoundOn CDN 串流。`null` 表示音檔尚未上架 |
| `offsetMs` | int \| null | 音檔時間 − 字幕時間，可能為負數。`null` 表示尚未校正，此時不提供跳播與高亮；`0` 是確認沒有偏移。跳播：`audio.currentTime = (startMs + offsetMs) / 1000`；高亮：以 `currentTime * 1000 - offsetMs` 比對 `startMs` / `endMs` |
| `segments` | array | 依 `startMs` 由小到大。沒有逐字稿時為 `[]`（不是 `null`） |
| `segments[].id` | int | 前端當 React key；之後可做段落錨點 |
| `segments[].startMs` / `endMs` | int | 毫秒 |
| `segments[].text` | string | |

- 其餘欄位（`id`、`episodeNumber`、`title`、`pubDate`、`durationSec`、`hasTranscript`）與列表相同。
- 第一階段不回傳逐字稿來源（`episodes.transcript_source`）。
- 一集約 1–2 小時，segments 預估數百到兩千筆，JSON 約 100–200 KB（gzip 後明顯更小），一次回傳。

### 音檔與逐字稿的四種組合

兩者各自獨立到位，前端要處理全部四種：

| `audioUrl` | `hasTranscript` | 顯示 |
|---|---|---|
| 有值 | `true` | 正常播放 + 跳播 |
| `null` | `true` | 只顯示逐字稿，標示「音檔尚未上架」 |
| 有值 | `false` | 可播放，標示「逐字稿處理中」 |
| `null` | `false` | 標示「處理中」 |

### 回應 404

找不到集數，回 ProblemDetails（見下）。

## 錯誤格式

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "Not Found",
  "status": 404
}
```

參數驗證失敗（`400`）時多一個 `errors` 物件：

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "pageSize": ["pageSize must be between 1 and 100."] }
}
```

前端只依賴 `status` 與 `title`；`errors` 的文字內容不保證固定，回應也可能多出 `traceId` 等欄位。

## GET /api/health

健康檢查，回 `200` 與純文字 `Healthy`。只表示 API 程序活著，不檢查 DB 連線。前端不使用。
