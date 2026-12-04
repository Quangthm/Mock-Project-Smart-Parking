import { useEffect, useRef, useState } from "react"
import type { AssistantOrigin } from "../../lib/assistantApi"
import { searchAssistantPlaces, type AssistantPlace } from "../../lib/assistantPlaceSearch"

export function AssistantLocationPicker({ disabled, action, onSelect, onRequestPlace, onCancelPlace, onNotice, enteringPlace, needsOrigin, gpsRequest, locale = "vi" }: {
  disabled: boolean; action?: { query: string } | null; locale?: "vi" | "en"; enteringPlace: boolean
  onSelect: (origin: AssistantOrigin, name: string) => void
  onRequestPlace: () => void; onCancelPlace: () => void
  onNotice: (text: string) => void; needsOrigin: boolean; gpsRequest: number
}) {
  const language = locale
  const en = language === "en"
  const [places, setPlaces] = useState<AssistantPlace[]>([])
  const [expanded, setExpanded] = useState(false)
  const [showAll, setShowAll] = useState(false)
  const setNotice = onNotice
  const [label, setLabel] = useState("")
  const [finding, setFinding] = useState(false)
  const [locating, setLocating] = useState(false)
  const gps = useRef<AssistantOrigin | undefined>(undefined)
  const attempt = useRef(0)
  const search = useRef<AbortController | null>(null)
  const alive = useRef(true)
  const trigger = useRef<HTMLButtonElement>(null)
  const container = useRef<HTMLDivElement>(null)
  const focusMenu = useRef(false)
  const lastGpsRequest = useRef(gpsRequest)
  useEffect(() => { alive.current = true; return () => { alive.current = false; attempt.current++; search.current?.abort() } }, [])
  useEffect(() => {
    search.current?.abort(); setPlaces([]); setFinding(false); setShowAll(false)
    setExpanded(Boolean(action))
    if (action) { attempt.current++; setLocating(false); void find(action.query) }
    return () => { search.current?.abort() }
  }, [action, language])
  useEffect(() => {
    if (!needsOrigin) {
      attempt.current++; search.current?.abort(); setLocating(false); lastGpsRequest.current = gpsRequest
      return
    }
    if (disabled || lastGpsRequest.current === gpsRequest) return
    lastGpsRequest.current = gpsRequest
    currentLocation()
  }, [gpsRequest, needsOrigin, disabled])
  useEffect(() => {
    if (!expanded || !focusMenu.current) return
    const option = container.current?.querySelector<HTMLButtonElement>("[data-place-choice]:not(:disabled), [data-place-entry]:not(:disabled)")
    if (option) { option.focus(); focusMenu.current = false }
  }, [expanded, places])
  useEffect(() => {
    if (expanded && places.length) container.current?.scrollIntoView({ block: "nearest", behavior: "smooth" })
  }, [expanded, places, showAll])

  async function find(text: string) {
    search.current?.abort()
    const controller = new AbortController()
    search.current = controller
    setFinding(true); setNotice(""); setPlaces([])
    try {
      const results = await searchAssistantPlaces(text, { signal: controller.signal, locale: language, proximity: gps.current })
      if (controller.signal.aborted || !alive.current) return
      setPlaces(results)
      if (!results.length) setNotice(en ? "No mapped place found. Try another name or use current location." : "Không tìm thấy địa điểm. Hãy thử tên khác hoặc dùng vị trí hiện tại.")
    } catch (error) {
      if (!controller.signal.aborted && alive.current) setNotice(error instanceof Error && error.message === "PLACE_KEY_MISSING"
        ? en ? "Place search is not available here. Use your current location." : "Tìm địa điểm chưa sẵn sàng. Bạn có thể dùng vị trí hiện tại."
        : en ? "Place search is unavailable. Try again or use current location." : "Tìm địa điểm đang lỗi. Hãy thử lại hoặc dùng vị trí hiện tại.")
    } finally { if (!controller.signal.aborted && alive.current) setFinding(false) }
  }
  function currentLocation() {
    const id = ++attempt.current
    if (!navigator.geolocation) { setNotice(en ? "Location is unsupported. Enter a place name." : "Trình duyệt không hỗ trợ vị trí. Hãy gõ tên địa điểm."); return }
    setLocating(true)
    search.current?.abort(); setFinding(false); setExpanded(false)
    setNotice(en ? "Getting your current location…" : "Đang lấy vị trí hiện tại…")
    navigator.geolocation.getCurrentPosition(position => {
      if (!alive.current || id !== attempt.current) return
      setLocating(false)
      const { latitude, longitude } = position.coords
      if (!Number.isFinite(latitude) || !Number.isFinite(longitude) || Math.abs(latitude) > 90 || Math.abs(longitude) > 180) {
        setNotice(en ? "Location unavailable. Enter a place name." : "Không lấy được vị trí hợp lệ. Hãy gõ tên địa điểm."); return
      }
      gps.current = { latitude, longitude, source: "gps" }
      search.current?.abort(); setFinding(false); setPlaces([])
      setLabel(en ? "Current location" : "Vị trí hiện tại"); setNotice("")
      onSelect(gps.current, en ? "Current location" : "Vị trí hiện tại")
    }, error => {
      if (!alive.current || id !== attempt.current) return
      setLocating(false)
      setNotice(en ? "Location denied or unavailable. Enter a place name." : error.code === 1 ? "Bạn đã từ chối quyền vị trí. Hãy gõ tên địa điểm." : error.code === 3 ? "Lấy vị trí đã hết giờ. Hãy gõ tên địa điểm." : "Không lấy được vị trí. Hãy gõ tên địa điểm.")
    }, { enableHighAccuracy: false, timeout: 10_000, maximumAge: 0 })
  }
  const tool = "min-h-11 shrink-0 rounded px-2 text-[11px] text-[var(--muted)] hover:text-[var(--fg)] focus-visible:outline-2 focus-visible:outline-[var(--primary)] disabled:opacity-50"
  const another = action || label ? en ? "None of these — another place" : "Không phải — nhập địa điểm khác" : en ? "Enter a place" : "Nhập địa điểm"
  function switchInput(cancel: boolean) {
    // Changing intent invalidates a pending GPS callback before the parent renders.
    attempt.current++; setLocating(false); search.current?.abort()
    setExpanded(false)
    if (cancel) onCancelPlace()
    else onRequestPlace()
  }
  if (!needsOrigin && !action && !enteringPlace) return null
  return <div ref={container} aria-label={en ? "Place suggestions" : "Gợi ý địa điểm"} className="space-y-1 pl-9 text-xs"
    onKeyDown={event => { if (event.key === "Escape" && expanded) { event.stopPropagation(); setExpanded(false); trigger.current?.focus() } }}>
    {action && <button ref={trigger} type="button" disabled={disabled} aria-label={en ? "Open place list" : "Mở danh sách địa điểm"} aria-expanded={expanded} className={`${tool} rounded-full border border-[var(--border)]`}
      onKeyDown={event => { if (event.key === "ArrowDown") { event.preventDefault(); focusMenu.current = true; if (expanded) { container.current?.querySelector<HTMLButtonElement>("[data-place-choice]:not(:disabled)")?.focus(); focusMenu.current = false } else setExpanded(true) } }}
      onClick={event => { focusMenu.current = event.detail === 0; setExpanded(value => !value) }}>{en ? "Place suggestions" : "Gợi ý địa điểm"} {expanded ? "▴" : "▾"}</button>}
    {expanded && action && <div aria-label={en ? "Mapped places" : "Địa điểm tìm được"} className="max-h-48 overflow-y-auto rounded-xl bg-[var(--card)] p-1">
      <div className="flex items-center justify-between gap-2 pl-2"><p className="text-[11px] text-[var(--muted)]">{en ? "Choose a place" : "Bạn muốn tìm quanh đâu?"}</p>
        <button type="button" className={tool} aria-label={en ? "Close place list" : "Đóng gợi ý địa điểm"} onClick={() => { setExpanded(false); trigger.current?.focus() }}>×</button></div>
      {finding && <p role="status" className="px-2 py-1">{en ? "Searching places…" : "Đang tìm địa điểm…"}</p>}
      {places.slice(0, showAll ? 5 : 3).map(place => <button key={place.id} data-place-choice type="button" disabled={disabled} className="min-h-11 w-full rounded-lg px-3 py-2 text-left hover:bg-[var(--card)] focus-visible:outline-2 focus-visible:outline-[var(--primary)] disabled:opacity-50"
        aria-label={`${en ? "Choose" : "Chọn"} ${place.name} — ${place.address}`} onClick={() => {
          attempt.current++; setLocating(false); search.current?.abort(); setFinding(false); setPlaces([]); setExpanded(false); setLabel(place.name); setNotice("")
          onSelect({ ...place.origin, source: "manual" }, place.name)
        }}><span title={place.name} className="block truncate font-medium">{place.name}</span><span title={place.address} className="block truncate text-[11px] text-[var(--muted)]">{place.address}</span>
        {place.distanceMeters !== undefined && <span className="block text-[11px]">{(place.distanceMeters / 1000).toFixed(1)} km {en ? "from GPS" : "từ GPS"}</span>}
      </button>)}
      {places.length > 3 && <button type="button" className={`${tool} w-full text-left underline`} onClick={() => setShowAll(value => !value)}>{showAll ? en ? "Show fewer" : "Thu gọn" : en ? `Show more (${places.length - 3})` : `Xem thêm (${places.length - 3})`}</button>}
    </div>}
    <div className="flex flex-wrap items-center gap-1">
      <button type="button" disabled={disabled || locating} aria-label={en ? "Use current location" : "Dùng vị trí hiện tại"} className={`${tool} rounded-full border border-[var(--border)]`} onClick={currentLocation}>{en ? "Use my location" : "Dùng vị trí của tôi"}</button>
      <button type="button" data-place-entry disabled={disabled} aria-label={another} className={`${tool} rounded-full border border-[var(--border)]`} onClick={() => switchInput(false)}>{action ? en ? "Another place" : "Địa điểm khác" : en ? "Enter a place" : "Nhập địa điểm"}</button>
      <button type="button" disabled={disabled} aria-label={en ? "Ask another question" : "Hỏi câu khác"} className={tool} onClick={() => switchInput(true)}>{en ? "Ask instead" : "Hỏi khác"}</button>
    </div>
  </div>
}
