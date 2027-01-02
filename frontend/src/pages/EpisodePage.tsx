import { useCallback, useEffect, useRef } from 'react'
import { Link, useParams } from 'react-router'
import { ApiError, fetchEpisode } from '../api/client'
import type { EpisodeDetail, Segment } from '../api/types'
import { Transcript } from '../components/Transcript'
import { useActiveSegment } from '../hooks/useActiveSegment'
import { useAsync } from '../hooks/useAsync'
import { formatEpisodeMeta } from '../lib/time'

export function EpisodePage() {
  const id = Number(useParams().id)
  const state = useAsync(`episode:${id}`, (signal) => fetchEpisode(id, signal))

  if (!Number.isInteger(id) || id <= 0) return <NotFound />
  if (state.status === 'loading') return <p className="muted">載入中…</p>
  if (state.status === 'error') {
    if (state.error instanceof ApiError && state.error.status === 404) return <NotFound />
    return <p className="error">載入失敗：{state.error.message}</p>
  }
  // key={id}：換集數時整個播放器重新建立，不會殘留上一集的播放狀態
  return <EpisodeView key={id} episode={state.data} />
}

function NotFound() {
  return (
    <p className="muted">
      找不到這一集。<Link to="/">回列表</Link>
    </p>
  )
}

/**
 * 音檔和逐字稿各自獨立到位，組合起來有四種狀況。
 * 兩者都有時，只有時間還沒校正才需要提示，其餘回傳 null。
 */
function pendingNotice(hasAudio: boolean, hasTranscript: boolean, hasOffset: boolean): string | null {
  if (hasAudio && hasTranscript) return hasOffset ? null : '逐字稿時間尚未校正，暫時不能點擊跳播'
  if (hasTranscript) return '音檔尚未上架'
  if (hasAudio) return '逐字稿處理中'
  return '處理中'
}

/**
 * 集數頁的「狀態擁有者」：持有 <audio> 的 ref，
 * 把「目前段落」往下傳給 Transcript，並提供 onSeek 讓 Transcript 回報點擊。
 */
function EpisodeView({ episode }: { episode: EpisodeDetail }) {
  const audioRef = useRef<HTMLAudioElement>(null)
  const { segments, offsetMs, audioUrl, hasTranscript } = episode
  const notice = pendingNotice(audioUrl != null, hasTranscript, offsetMs !== null)
  // 有音檔、而且時間已校正，才能從逐字稿跳播
  const canSeek = audioUrl != null && offsetMs !== null
  const activeIndex = useActiveSegment(audioRef, segments, offsetMs)

  useEffect(() => {
    document.title = `${episode.title}｜Podcast 逐字稿`
    return () => {
      document.title = 'Podcast 逐字稿'
    }
  }, [episode.title])

  const seek = useCallback(
    (seg: Segment) => {
      const audio = audioRef.current
      if (!audio || offsetMs === null) return
      // 音檔時間 = 字幕時間 + offset
      audio.currentTime = (seg.startMs + offsetMs) / 1000
      // play() 回傳 Promise；瀏覽器擋自動播放等情況會 reject，忽略即可（使用者可自己按播放）
      audio.play().catch(() => {})
    },
    [offsetMs],
  )

  return (
    <article className="episode">
      <header className="player">
        {/* RSS 標題本身已含「EP360」，這裡不再另外顯示集數 */}
        <h1>{episode.title}</h1>
        <p className="meta">
          {formatEpisodeMeta(episode.pubDate, episode.durationSec)}
        </p>
        {/* preload="metadata"：只先抓長度等資訊，不預先下載整個音檔，省流量 */}
        {audioUrl != null && <audio ref={audioRef} src={audioUrl} controls preload="metadata" />}
        {notice && <p className="notice">{notice}</p>}
      </header>
      {hasTranscript && (
        // 不能跳播就不給 onSeek，時間戳會變成純文字，不會出現按了沒反應的按鈕
        <Transcript segments={segments} activeIndex={activeIndex} onSeek={canSeek ? seek : undefined} />
      )}
    </article>
  )
}
