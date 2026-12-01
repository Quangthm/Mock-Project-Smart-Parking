import type { Conversation } from "../../lib/assistantApi"

type Props = {
  rows: Conversation[]; currentId?: string; trash: boolean; busy: boolean; enabled: boolean
  hasMore: boolean; notice: string
  back: () => void; create: () => void; toggleTrash: () => void; more: () => void; retry: () => void
  select: (row: Conversation) => void; remove: (row: Conversation) => void; restore: (row: Conversation) => void
}

function day(value: string) {
  return new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Ho_Chi_Minh", year: "numeric", month: "2-digit", day: "2-digit" }).format(new Date(value))
}
function time(value: string) {
  return new Date(value).toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh", day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit" })
}
const smallButton = "min-h-11 rounded-lg px-2 text-xs text-[var(--muted)] hover:bg-[var(--card)] focus-visible:outline-2 focus-visible:outline-[var(--primary)] disabled:opacity-40"
function focusHeading(heading: HTMLHeadingElement | null) { heading?.focus() }

export function AssistantHistoryPanel(props: Props) {
  const today = day(new Date().toISOString())
  const groups = [
    { name: "Hôm nay", rows: props.rows.filter(row => day(row.lastMessageAt ?? row.createdAt) === today) },
    { name: "Trước đó", rows: props.rows.filter(row => day(row.lastMessageAt ?? row.createdAt) !== today) },
  ]
  return <div className="flex min-h-0 flex-1 flex-col" aria-label={props.trash ? "Đã xóa gần đây" : "Lịch sử chat"}>
    <div className="flex shrink-0 items-center justify-between gap-1 border-b border-[var(--border)] px-2">
      <button type="button" className={smallButton} onClick={props.back}>‹ Quay lại</button>
      <h3 ref={focusHeading} tabIndex={-1} className="text-sm font-medium focus-visible:outline-2 focus-visible:outline-[var(--primary)]">{props.trash ? "Đã xóa gần đây" : "Lịch sử"}</h3>
      <button type="button" className={smallButton} disabled={props.busy || !props.enabled} onClick={props.create}>＋ Mới</button>
    </div>
    <div className="min-h-0 flex-1 overflow-y-auto px-3 py-2" aria-busy={props.busy}>
      {props.trash && <p className="mb-3 text-xs leading-relaxed text-[var(--muted)]">Chat đã xóa có thể khôi phục trong 7 ngày kể từ lúc xóa.</p>}
      {props.notice && <div role="status" className="mb-2 text-xs"><p>{props.notice}</p><button type="button" disabled={props.busy} onClick={props.retry} className={smallButton}>Tải lại danh sách</button></div>}
      {!props.busy && !props.rows.length && <div className="py-8 text-center text-sm text-[var(--muted)]">
        <p>{props.trash ? "Không có chat đã xóa gần đây." : "Bạn chưa có cuộc trò chuyện nào."}</p>
        {!props.trash && <button type="button" className={smallButton} disabled={!props.enabled} onClick={props.create}>Bắt đầu trò chuyện</button>}
      </div>}
      {groups.filter(group => group.rows.length > 0).map(group => <div key={group.name} className="mb-3">
        <p className="px-2 py-2 text-[11px] font-medium text-[var(--muted)]">{group.name}</p>
        <ul className="space-y-1">{group.rows.map(row => <li key={row.id} className="flex items-center gap-1 rounded-xl hover:bg-[var(--card)]">
          <button type="button" disabled={props.busy || props.trash} onClick={() => props.select(row)}
            aria-label={`Mở ${row.title}`}
            aria-current={!props.trash && row.id === props.currentId ? "true" : undefined}
            className="min-h-14 min-w-0 flex-1 rounded-xl px-3 py-2 text-left focus-visible:outline-2 focus-visible:outline-[var(--primary)] disabled:cursor-default">
            <span className="flex items-center justify-between gap-2"><span className="truncate text-sm font-medium">{row.title}</span>
              {!props.trash && row.id === props.currentId && <span className="shrink-0 text-[10px] text-[var(--muted)]">Đang mở</span>}</span>
            <span className="mt-1 block text-[11px] text-[var(--muted)]">{time(row.createdAt)}</span>
            {props.trash && row.expiresAt && <span className="block text-[11px] text-[var(--muted)]">Khôi phục trước {time(row.expiresAt)}</span>}
          </button>
          {props.trash ? <button type="button" className={smallButton} disabled={props.busy || !row.expiresAt || Date.parse(row.expiresAt) <= Date.now()} onClick={() => props.restore(row)} aria-label={`Khôi phục ${row.title}`}>Khôi phục</button>
            : <details className="relative shrink-0"><summary aria-label={`Tùy chọn ${row.title}`} className={`${smallButton} grid w-11 cursor-pointer list-none place-items-center`}>⋯</summary>
              <div className="absolute right-0 z-10 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-1 shadow-lg">
                <button type="button" aria-label={`Xóa ${row.title}`} className={`${smallButton} whitespace-nowrap`} disabled={props.busy} onClick={() => props.remove(row)}>Xóa {row.title}</button>
              </div>
            </details>}
        </li>)}</ul>
      </div>)}
      {props.busy && <p role="status" className="px-2 py-3 text-xs text-[var(--muted)]">Đang tải…</p>}
      {props.hasMore && <button type="button" disabled={props.busy} className={`${smallButton} w-full`} onClick={props.more}>Xem thêm</button>}
    </div>
    <button type="button" disabled={props.busy} className={`${smallButton} shrink-0 border-t border-[var(--border)]`} onClick={props.toggleTrash}>{props.trash ? "Về lịch sử chat" : "Đã xóa gần đây"}</button>
  </div>
}
