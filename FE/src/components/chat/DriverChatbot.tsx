import { useEffect, useId, useLayoutEffect, useRef, useState, useSyncExternalStore } from "react"
import { assistantApi, assistantConfigured, type AssistantOrigin, type ChatMessage, type Conversation } from "../../lib/assistantApi"
import { assistantParkingCard, type AssistantSiteSelection } from "../../lib/assistantParkingCard"
import { assistantBookingGuidance, assistantBookingEntryNotice, assistantBookingPayload, assistantDraftExpired, assistantVehicleChoice,
  bookingTimeInput, createAssistantBookingDraft, beginBookingPreview, interpretBookingTurn,
  type AssistantBookingDraft, type AssistantBookingEntryIntent, type AssistantVehicleChoice, type BookingTurn } from "../../lib/assistantBookingPreview"
import { AuthApiError, getAuthSessionGeneration, subscribeAuthSession } from "../../lib/authApi"
import { UntitledIcon } from "../icon/UntitledIcon"

const suggestions = ["SmartPark là gì?", "Cách tìm bãi?", "Cách đặt chỗ?"]

type PendingRequest = {
  conversationId: string
  requestId: string
  original?: { clientMessageId: string; expectedRevision: number; message: string; origin?: AssistantOrigin }
}

function record(value: unknown): Record<string, unknown> {
  if (!value || typeof value !== "object" || Array.isArray(value)) return {}
  const fields = value as Record<string, unknown>
  // Persisted cards/actions can retain .NET property casing inside JSON elements.
  // Prefer canonical wire keys while keeping existing conversation history readable.
  const normalized: Record<string, unknown> = { ...fields }
  for (const [key, entry] of Object.entries(fields)) {
    const wireKey = key.charAt(0).toLowerCase() + key.slice(1)
    if (!Object.prototype.hasOwnProperty.call(normalized, wireKey)) normalized[wireKey] = entry
  }
  return normalized
}
function label(value: unknown) { return typeof value === "string" ? value : "" }
function date(value: unknown) {
  const time = Date.parse(label(value))
  return Number.isFinite(time) ? new Date(time).toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" }) : "Chưa xác định"
}
function MessageCards({ message, detail, select, selectVehicle, disabled }: { message: ChatMessage; detail: (id: string) => void; select: (site: AssistantSiteSelection) => void; selectVehicle: (vehicle: AssistantVehicleChoice) => void; disabled: boolean }) {
  const allowed = new Set(message.actions.map(record).filter(action => action.type === "view_reservation")
    .map(action => label(action.reservationId)).filter(id => /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(id)))
  return message.cards.slice(0, 20).map((value, index) => {
    const card = record(value)
    const parking = record(card.parking)
    const reservation = record(card.reservation)
    const presentation = assistantParkingCard(value)
    if (card.type === "vehicles" && Array.isArray(card.items)) return <div key={index} className="border-t border-[var(--border)] pt-2">
      {card.items.slice(0, 20).map((vehicle, row) => <div key={row}>
        <p>{label(record(vehicle).displayLabel)} · {label(record(vehicle).vehicleType)}</p>
        {assistantVehicleChoice(vehicle) && <button type="button" className="min-h-11 underline disabled:opacity-50" disabled={disabled}
          onClick={() => selectVehicle(assistantVehicleChoice(vehicle)!)}>Chọn xe {label(record(vehicle).displayLabel)}</button>}
      </div>)}
      {card.truncated === true && <p>Danh sách đã được rút gọn.</p>}
    </div>
    if (card.type === "reservation" && label(reservation.id)) return <div key={index} className="border-t border-[var(--border)] pt-2">
      <strong>{label(record(reservation.vehicle).displayLabel)}</strong>
      <p>{date(reservation.startAt)} – {date(reservation.endAt)}</p>
      <p>{label(reservation.status)} · Dữ liệu lúc {date(reservation.asOf)}</p>
      {allowed.has(label(reservation.id))
        ? <button type="button" disabled={disabled} className="min-h-11 underline disabled:opacity-50" onClick={() => detail(label(reservation.id))}>Xem chi tiết mới nhất</button>
        : <p className="break-all text-xs">Mã lịch đặt {label(reservation.id)}</p>}
    </div>
    if (card.type === "parking" && label(parking.name)) return <div key={index} className="border-t border-[var(--border)] pt-2">
      <strong>{label(parking.name)}</strong><p>{label(parking.address)}</p>
      <p>{presentation.kind} · {label(card.vehicleType) || label(record(parking.availability).kind)}</p>
      {card.startAt && card.endAt ? <p>{date(card.startAt)} – {date(card.endAt)} (giờ Việt Nam)</p> : null}
      <p>{presentation.capacity}</p>
      <p>{presentation.pricing}</p>
      <p className="text-xs">Cần chọn ô đỗ thật và xem báo giá mới; kết quả này không giữ chỗ hoặc cam kết được vào bãi.</p>
      <p>Dữ liệu lúc {date(card.asOf)}</p>
      {presentation.selection && <button type="button" className="min-h-11 underline disabled:opacity-50" disabled={disabled}
        onClick={() => select(presentation.selection!)}>Chọn bãi</button>}
    </div>
    return null
  })
}

type DriverChatbotProps = {
  pendingQuestion?: string
  onUseQuestion?: () => void
  allowBookingPreview?: boolean
  // Replace the structural seam with Booking FE's exports after D12 is merged.
  openBookingEntry?: (intent: AssistantBookingEntryIntent) => Promise<unknown>
}

export function DriverChatbot(props: DriverChatbotProps) {
  const generation = useSyncExternalStore(subscribeAuthSession, getAuthSessionGeneration)
  if (!assistantConfigured) return null
  return <DriverChatSession key={generation} generation={generation} {...props} />
}

function DriverChatSession({ generation, pendingQuestion, onUseQuestion, allowBookingPreview, openBookingEntry }: DriverChatbotProps & { generation: number }) {
  const [open, setOpen] = useState(false)
  const [enabled, setEnabled] = useState(false)
  const [hasSavedChat, setHasSavedChat] = useState(false)
  const [busy, setBusy] = useState(false)
  const [notice, setNotice] = useState("")
  const [input, setInput] = useState("")
  const [origin, setOrigin] = useState<AssistantOrigin | undefined>()
  const [locating, setLocating] = useState(false)
  const [locationNotice, setLocationNotice] = useState("")
  const [manualLatitude, setManualLatitude] = useState("")
  const [manualLongitude, setManualLongitude] = useState("")
  const [selectedSite, setSelectedSite] = useState<AssistantBookingDraft | null>(null)
  const [selectedVehicle, setSelectedVehicle] = useState<AssistantVehicleChoice | null>(null)
  const openingEntry = useRef(false)
  const [entryBusy, setEntryBusy] = useState(false)
  const locationAttempt = useRef(0)
  const [conversation, setConversation] = useState<Conversation | null>(null)
  const [messages, setMessages] = useState<ChatMessage[]>([])
  const [booking, setBooking] = useState<BookingTurn | null>(null)
  const [bookingInput, setBookingInput] = useState("")
  const [historyCursor, setHistoryCursor] = useState<string | null>(null)
  const [pending, setPending] = useState<PendingRequest | null>(null)
  const [canResend, setCanResend] = useState(false)
  const active = useRef<AbortController | null>(null)
  const creation = useRef<{ id: string; locale: "vi" | "en" } | null>(null)
  const resetDialog = useRef<HTMLDialogElement>(null)
  const launcher = useRef<HTMLButtonElement>(null)
  const wasOpen = useRef(false)
  const resetTitle = useId()
  const scroll = useRef<HTMLDivElement>(null)
  const scrollHeightBeforePrepend = useRef<number | null>(null)
  useLayoutEffect(() => {
    if (!open || !scroll.current) return
    const area = scroll.current
    const before = scrollHeightBeforePrepend.current
    area.scrollTop = before === null ? area.scrollHeight : area.scrollTop + area.scrollHeight - before
    scrollHeightBeforePrepend.current = null
  }, [messages, booking, open])
  useEffect(() => () => { active.current?.abort(); locationAttempt.current++ }, [])
  useEffect(() => {
    const closing = wasOpen.current && !open
    wasOpen.current = open
    if (!open) { if (closing) launcher.current?.focus(); return }
    const escape = (event: KeyboardEvent) => {
      if (event.key === "Escape" && !resetDialog.current?.open) {
        event.preventDefault()
        setOpen(false)
      }
    }
    document.addEventListener("keydown", escape)
    return () => document.removeEventListener("keydown", escape)
  }, [open])
  useEffect(() => {
    const controller = new AbortController()
    let checking = false
    async function refresh() {
      if (document.hidden || checking || controller.signal.aborted) return
      checking = true
      let available = false
      try {
        try {
          available = (await assistantApi.capabilities(controller.signal)).enabled === true
        } catch { /* History can still be available when generation readiness fails. */ }
        if (controller.signal.aborted) return
        setEnabled(available)
        if (!available) {
          setBooking(null)
          setBookingInput("")
          setSelectedSite(null)
          setSelectedVehicle(null)
          const saved = await assistantApi.conversations(null, controller.signal)
          if (!controller.signal.aborted) setHasSavedChat(saved.items.length > 0)
        }
      } catch {
        // Keep the last known history state during a temporary failure.
      } finally { checking = false }
    }
    void refresh()
    const interval = window.setInterval(refresh, 30_000)
    window.addEventListener("focus", refresh)
    document.addEventListener("visibilitychange", refresh)
    return () => {
      controller.abort()
      window.clearInterval(interval)
      window.removeEventListener("focus", refresh)
      document.removeEventListener("visibilitychange", refresh)
    }
  }, [open])

  async function run(work: (signal: AbortSignal) => Promise<void>,
    failureNotice = "Không tải được dữ liệu trợ lý. Nếu vừa gửi câu hỏi, hãy kiểm tra kết quả trước khi gửi câu khác.") {
    if (active.current || generation !== getAuthSessionGeneration()) return
    const controller = new AbortController()
    active.current = controller
    setBusy(true)
    setNotice("")
    try { await work(controller.signal) }
    catch {
      if (!controller.signal.aborted && generation === getAuthSessionGeneration())
        setNotice(failureNotice)
    } finally {
      if (active.current === controller) active.current = null
      if (!controller.signal.aborted) setBusy(false)
    }
  }
  async function loadHistory(id: string, signal: AbortSignal, cursor?: string) {
    const history = await assistantApi.history(id, cursor, signal)
    if (signal.aborted || generation !== getAuthSessionGeneration()) return
    setHasSavedChat(true)
    scrollHeightBeforePrepend.current = cursor ? scroll.current?.scrollHeight ?? null : null
    setMessages(previous => cursor ? [...history.items, ...previous] : history.items)
    setHistoryCursor(history.nextCursor)
    // Older pages use a fixed message snapshot even when their metadata is newer.
    if (cursor) return
    if (conversation && conversation.id !== history.conversation.id) { setBooking(null); setSelectedSite(null) }
    setConversation(history.conversation)
    setPending(history.activeRequestClientMessageId
      ? { conversationId: id, requestId: history.activeRequestClientMessageId } : null)
    setCanResend(false)
  }
  function loadOlderMessages() {
    if (!conversation || !historyCursor || busy || pending) return
    void run(signal => loadHistory(conversation.id, signal, historyCursor))
  }
  function openHistory() {
    setEnabled(false)
    setOpen(true)
    void run(async signal => {
      const page = await assistantApi.conversations(null, signal)
      if (signal.aborted || generation !== getAuthSessionGeneration()) return
      const current = page.items[0]
      if (!current) {
        if (conversation) resetConversation()
      } else if (!pending || pending.conversationId !== current.id) await loadHistory(current.id, signal)
    })
  }
  function send(text: string) {
    if (!enabled || active.current || openingEntry.current || pending || !text.trim() || generation !== getAuthSessionGeneration()) return
    const guidance = assistantBookingGuidance(text)
    if (guidance) { setNotice(guidance); setInput(""); return }
    const searchOrigin = origin ? { ...origin } : undefined
    void run(async signal => {
      const attempt = conversation ? null : (creation.current ??= { id: crypto.randomUUID(), locale: "vi" })
      let current = conversation
      if (attempt) {
        try { current = await assistantApi.create(attempt.id, attempt.locale, signal) }
        catch (error) {
          if (!(error instanceof AuthApiError) || !["CONVERSATION_EXISTS", "RESOURCE_NOT_FOUND"].includes(error.code ?? "")) throw error
          const page = await assistantApi.conversations(null, signal)
          if (signal.aborted || generation !== getAuthSessionGeneration()) return
          resetConversation()
          if (page.items[0]) await loadHistory(page.items[0].id, signal)
          if (!signal.aborted) {
            setInput(text)
            setNotice("Đoạn chat đã thay đổi. Kiểm tra đoạn chat hiện tại trước khi gửi lại.")
          }
          return
        }
      }
      if (signal.aborted || generation !== getAuthSessionGeneration()) return
      if (!current) return
      setConversation(current)
      setHasSavedChat(true)
      creation.current = null
      const requestId = crypto.randomUUID()
      const original = { clientMessageId: requestId, expectedRevision: current.revision, message: text, ...(searchOrigin ? { origin: searchOrigin } : {}) }
      setPending({ conversationId: current.id, requestId, original })
      setCanResend(false)
      setInput("")
      const result = await dispatch(current.id, original, signal)
      if (!result) return
      if (signal.aborted || generation !== getAuthSessionGeneration()) return
      if (result.state !== "running") {
        await loadHistory(current.id, signal)
        if (result.state !== "completed") setNotice("Yêu cầu đã kết thúc mà không có câu trả lời.")
      }
    })
  }
  function stopBookingPreview() {
    setBooking(null)
    setBookingInput("")
  }

  function updateBookingPreview() {
    if (!allowBookingPreview || !enabled || active.current || pending || !booking ||
        generation !== getAuthSessionGeneration()) return
    const guidance = assistantBookingGuidance(bookingInput)
    if (guidance) { setNotice(guidance); setBookingInput(""); return }
    const turn = interpretBookingTurn(booking, bookingInput)
    if (!turn) {
      setNotice("Hãy nhập thông tin bản nháp hoặc chọn Bỏ bản nháp để quay lại hỏi trợ lý.")
      return
    }
    setBooking(turn)
    setBookingInput("")
    setNotice("")
  }
  async function dispatch(id: string, original: NonNullable<PendingRequest["original"]>, signal: AbortSignal) {
    try { return await assistantApi.send(id, original, signal) }
    catch (error) {
      if (!(error instanceof AuthApiError) || error.status !== 409 ||
          !["REVISION_CONFLICT", "CONVERSATION_BUSY"].includes(error.code ?? "")) throw error
      if (signal.aborted || generation !== getAuthSessionGeneration()) return
      setPending(null)
      setCanResend(false)
      setInput(original.message)
      await loadHistory(id, signal)
      if (!signal.aborted) setNotice("Hội thoại vừa thay đổi. Kiểm tra lịch sử trước khi gửi lại.")
    }
  }
  function recover(action: "check" | "cancel" | "resend" = "check") {
    if (!pending) return
    void run(async signal => {
      let result
      try {
        result = action === "resend" && pending.original
          ? await dispatch(pending.conversationId, pending.original, signal)
          : await (action === "cancel" ? assistantApi.cancel : assistantApi.result)(pending.conversationId, pending.requestId, signal)
      } catch (error) {
        if (!(error instanceof AuthApiError) || error.status !== 404 || action !== "check") throw error
        if (signal.aborted || generation !== getAuthSessionGeneration()) return
        try { await assistantApi.history(pending.conversationId, null, signal) }
        catch (historyError) {
          if (!(historyError instanceof AuthApiError) || historyError.status !== 404) throw historyError
          if (signal.aborted || generation !== getAuthSessionGeneration()) return
          resetConversation()
          setPending(null)
          setCanResend(false)
          setInput(pending.original?.message ?? "")
          setNotice("Hội thoại không còn khả dụng. Bạn có thể mở hội thoại khác.")
          return
        }
        if (signal.aborted || generation !== getAuthSessionGeneration()) return
        if (!pending.original) {
          await loadHistory(pending.conversationId, signal)
          return
        }
        setCanResend(true)
        setNotice("Chưa tìm thấy yêu cầu. Bạn có thể tra lại hoặc gửi lại với cùng mã yêu cầu.")
        return
      }
      if (!result || signal.aborted || generation !== getAuthSessionGeneration()) return
      setCanResend(false)
      if (result.state === "running") setNotice("Yêu cầu vẫn đang xử lý.")
      else {
        await loadHistory(pending.conversationId, signal)
        if (result.state !== "completed") setNotice("Yêu cầu đã kết thúc mà không có câu trả lời.")
      }
    })
  }
  function resetConversation() {
    setConversation(null)
    stopBookingPreview()
    setHasSavedChat(false)
    setMessages([])
    setHistoryCursor(null)
    setPending(null)
    setCanResend(false)
    creation.current = null
    setSelectedSite(null)
    setSelectedVehicle(null)
    setOrigin(undefined)
    locationAttempt.current++
    setLocating(false)
    setLocationNotice("")
    setManualLatitude("")
    setManualLongitude("")
  }

  function chooseSite(site: AssistantSiteSelection) {
    if (!enabled || active.current || pending || openingEntry.current || generation !== getAuthSessionGeneration()) return
    const draft = createAssistantBookingDraft(site, generation)
    setSelectedSite(selectedVehicle && site.vehicleType === "CAR"
      ? { ...draft, vehicleId: selectedVehicle.id, vehicleLabel: selectedVehicle.displayLabel } : draft)
    setNotice("")
  }

  function chooseVehicle(vehicle: AssistantVehicleChoice) {
    if (!enabled || active.current || pending || openingEntry.current || generation !== getAuthSessionGeneration()) return
    if (selectedSite && assistantDraftExpired(selectedSite, generation)) {
      setNotice("Nháp đã hết hạn 15 phút. Hãy tìm và chọn lại bãi để xem lại thông tin.")
      return
    }
    setSelectedVehicle(vehicle)
    if (selectedSite?.vehicleType === "CAR") setSelectedSite({ ...selectedSite, vehicleId: vehicle.id, vehicleLabel: vehicle.displayLabel })
    setNotice("Đã chọn xe từ danh sách của bạn. Form đặt chỗ sẽ kiểm tra lại xe.")
  }

  function editDraft(field: "startAt" | "endAt", value: string) {
    if (!selectedSite || openingEntry.current || generation !== getAuthSessionGeneration()) return
    if (assistantDraftExpired(selectedSite, generation)) {
      setNotice("Nháp đã hết hạn 15 phút. Hãy tìm và chọn lại bãi để xem lại thông tin.")
      return
    }
    setSelectedSite({ ...selectedSite, [field]: value ? `${value}:00+07:00` : undefined })
    setNotice("")
  }

  async function openSelectedBooking() {
    if (!enabled || !selectedSite || openingEntry.current || active.current || pending || generation !== getAuthSessionGeneration()) return
    if (assistantDraftExpired(selectedSite, generation)) {
      setNotice("Nháp đã hết hạn 15 phút. Hãy tìm và chọn lại bãi để xem lại thông tin.")
      return
    }
    const intent = assistantBookingPayload(selectedSite, generation)
    if (!intent) {
      setNotice(selectedSite.vehicleType !== "CAR" ? "Form đặt chỗ hiện chỉ hỗ trợ ô tô (CAR)."
        : "Xe hoặc khung giờ chưa hợp lệ. Hãy sửa nháp: giờ đến phải ở tương lai, giờ đi sau giờ đến; có thể bỏ trống để chọn trên form.")
      return
    }
    if (!openBookingEntry) {
      window.dispatchEvent(new CustomEvent("sp:dashboard-nav", { detail: "find" }))
      setNotice(`Hãy chọn lại bãi ${selectedSite.name} và khung giờ đã xem trên màn hình tìm bãi. Chưa có điền sẵn hoặc mở form từ chat.`)
      return
    }
    openingEntry.current = true
    setEntryBusy(true)
    try {
      const result = await openBookingEntry(intent)
      if (generation === getAuthSessionGeneration()) setNotice(assistantBookingEntryNotice(result))
    } catch {
      if (generation === getAuthSessionGeneration()) setNotice(assistantBookingEntryNotice("site_lookup_failed"))
    } finally {
      openingEntry.current = false
      if (generation === getAuthSessionGeneration()) setEntryBusy(false)
    }
  }

  function useCurrentLocation() {
    const attempt = ++locationAttempt.current
    if (!navigator.geolocation) {
      setLocating(false)
      setLocationNotice("Trình duyệt không hỗ trợ vị trí. Bạn có thể chọn vị trí thủ công.")
      return
    }
    setLocating(true)
    setLocationNotice("Đang xin vị trí hiện tại…")
    navigator.geolocation.getCurrentPosition(position => {
      if (attempt !== locationAttempt.current || generation !== getAuthSessionGeneration()) return
      setLocating(false)
      const { latitude, longitude } = position.coords
      if (!Number.isFinite(latitude) || !Number.isFinite(longitude) || Math.abs(latitude) > 90 || Math.abs(longitude) > 180) {
        setLocationNotice("Không lấy được vị trí hợp lệ. Bạn có thể chọn vị trí thủ công.")
        return
      }
      setOrigin({ latitude, longitude, source: "gps" })
      setLocationNotice("Đã chọn vị trí GPS. Vị trí chỉ dùng cho tìm bãi.")
    }, error => {
      if (attempt !== locationAttempt.current || generation !== getAuthSessionGeneration()) return
      setLocating(false)
      setLocationNotice(error.code === 1 ? "Bạn đã từ chối quyền vị trí. Hãy chọn vị trí thủ công hoặc cấp quyền rồi thử lại."
        : error.code === 3 ? "Lấy vị trí đã hết giờ. Bạn có thể thử lại hoặc chọn vị trí thủ công."
          : "Không lấy được vị trí. Bạn có thể thử lại hoặc chọn vị trí thủ công.")
    }, { enableHighAccuracy: false, timeout: 10_000, maximumAge: 0 })
  }

  function useManualLocation() {
    if (!manualLatitude.trim() || !manualLongitude.trim()) { setLocationNotice("Hãy nhập đủ vị trí thủ công."); return }
    const latitude = Number(manualLatitude), longitude = Number(manualLongitude)
    if (!Number.isFinite(latitude) || !Number.isFinite(longitude) || Math.abs(latitude) > 90 || Math.abs(longitude) > 180) {
      setLocationNotice("Vị trí thủ công không hợp lệ."); return
    }
    locationAttempt.current++
    setLocating(false)
    setOrigin({ latitude, longitude, source: "manual" })
    setLocationNotice("Đã chọn vị trí thủ công. GPS đang chờ sẽ không thay đổi lựa chọn này.")
  }
  function confirmReset() {
    if (!conversation) return
    const id = conversation.id
    void run(async signal => {
      try { await assistantApi.reset(id, signal) }
      catch (error) {
        if (!(error instanceof AuthApiError) || error.status !== 404 || error.code !== "RESOURCE_NOT_FOUND") throw error
        const page = await assistantApi.conversations(null, signal)
        if (signal.aborted || generation !== getAuthSessionGeneration()) return
        const current = page.items[0]
        if (current?.id === id) throw error
        if (current) {
          await loadHistory(current.id, signal)
          if (!signal.aborted) setNotice("Đoạn chat đã thay đổi ở phiên khác.")
          return
        }
      }
      if (signal.aborted || generation !== getAuthSessionGeneration()) return
      resetConversation()
      setInput("")
    }, "Chưa xác nhận được việc tạo chat mới. Bạn có thể thử lại hoặc mở lại khung chat để kiểm tra.")
  }

  if (!open && !enabled && !hasSavedChat) return null
  return <div className={`smartparking-chat-shell bottom-[calc(6rem+env(safe-area-inset-bottom))] right-4 sm:bottom-[calc(1rem+env(safe-area-inset-bottom))] ${open
    ? "is-open h-[min(520px,calc(100dvh-11rem-env(safe-area-inset-bottom)))] w-[min(380px,calc(100vw-2rem))] sm:h-[min(520px,calc(100dvh-6rem-env(safe-area-inset-bottom)))]"
    : "size-14"}`}>
    {!open ? <button ref={launcher} type="button" className="smartparking-chat-launcher" aria-label="Trợ lý · Lịch sử" aria-expanded={false} title="SmartParking AI" onClick={openHistory}>
      <UntitledIcon name="sparkles" size={23} />
    </button>
      : <section aria-label="Trợ lý SmartParking" className="smartparking-chat-window">
        <header className="flex shrink-0 items-center gap-2.5 border-b border-[var(--border)] px-4 py-3">
          <span className="flex size-9 shrink-0 items-center justify-center rounded-xl bg-[var(--primary)] text-[var(--primary-fg)]"><UntitledIcon name="sparkles" size={18} /></span>
          <div className="min-w-0 flex-1">
            <h2 className="truncate text-sm font-semibold">SmartParking AI</h2>
            <p className="text-[11px] text-[var(--muted)]">Mình có thể giúp gì?</p>
          </div>
          <button type="button" disabled={busy || !conversation} onClick={() => {
            if (!resetDialog.current) return
            resetDialog.current.returnValue = ""
            resetDialog.current.showModal()
          }}
            className="flex min-h-11 items-center gap-1 rounded-full px-3 text-xs font-medium text-[var(--muted)] hover:bg-[var(--card)] focus-visible:outline-2 focus-visible:outline-[var(--primary)] disabled:opacity-40">
            <UntitledIcon name="plus" size={15} /> Mới
          </button>
          <button type="button" aria-label="Đóng" onClick={() => setOpen(false)}
            className="grid size-11 shrink-0 place-items-center rounded-full text-[var(--muted)] hover:bg-[var(--card)] focus-visible:outline-2 focus-visible:outline-[var(--primary)]">
            <UntitledIcon name="x" size={17} />
          </button>
        </header>
        <dialog ref={resetDialog} aria-labelledby={resetTitle} aria-describedby={`${resetTitle}-description`} className="fixed inset-0 m-auto w-[min(24rem,calc(100vw-2rem))] rounded-2xl border border-[var(--border)] bg-[var(--bg)] p-5 text-[var(--fg)] backdrop:bg-black/45"
          onClose={event => { if (event.currentTarget.returnValue === "reset") confirmReset() }}>
          <h3 id={resetTitle} className="text-base font-semibold">Tạo đoạn chat mới?</h3>
          <p id={`${resetTitle}-description`} className="mt-2 text-sm leading-relaxed">Đoạn chat hiện tại sẽ biến mất khỏi lịch sử ngay và đến hạn xóa vĩnh viễn sau 7 ngày, trừ khi có yêu cầu lưu giữ đã được phê duyệt.</p>
          <form method="dialog" className="mt-5 flex flex-wrap justify-end gap-2">
            <button type="submit" value="keep" autoFocus className="btn-outline min-h-11">Giữ đoạn chat</button>
            <button type="submit" value="reset" className="btn-primary min-h-11">Tạo chat mới</button>
          </form>
        </dialog>
        <div ref={scroll} className="min-h-0 flex-1 space-y-4 overflow-y-auto px-4 py-4 text-sm" aria-live="polite" aria-relevant="additions text"
          onScroll={event => {
            const area = event.currentTarget
            if (area.scrollTop <= 16 && area.scrollHeight > area.clientHeight) loadOlderMessages()
          }}>
          {!enabled && <p>Hiện chỉ có thể xem lịch sử. Gửi câu hỏi chưa khả dụng.</p>}
          {enabled && !busy && !pending && !messages.length && !booking && <div className="space-y-4">
            <div className="flex items-start gap-2.5">
              <span className="flex size-7 shrink-0 items-center justify-center rounded-lg bg-[var(--card)] text-[var(--primary)]"><UntitledIcon name="sparkles" size={15} /></span>
              <p className="max-w-[86%] rounded-2xl rounded-tl-sm bg-[var(--card)] px-3.5 py-2.5 leading-relaxed">Xin chào! Mình có thể giải đáp các câu hỏi về SmartParking.</p>
            </div>
            <div className="space-y-2 pl-9">
              <p className="text-xs font-medium text-[var(--muted)]">Bạn có thể hỏi</p>
              <div className="flex flex-wrap gap-2">{suggestions.map(question => (
                <button key={question} type="button" onClick={() => send(question)} className="min-h-11 rounded-full border border-[var(--border)] px-3 text-left text-xs hover:border-[var(--primary)] focus-visible:outline-2 focus-visible:outline-[var(--primary)]">{question}</button>
              ))}</div>
            </div>
          </div>}
          {pendingQuestion && <div className="space-y-1 border-b border-[var(--border)] pb-2">
            <p className="break-words">Câu hỏi trước khi đăng nhập: {pendingQuestion}</p>
            <button type="button" disabled={!enabled || busy || Boolean(pending)} className="min-h-11 underline" onClick={() => {
              setInput(pendingQuestion)
              onUseQuestion?.()
            }}>Đưa vào ô soạn</button>
          </div>}
          {historyCursor && conversation && <button type="button" disabled={busy || Boolean(pending)} className="min-h-11 underline"
            onClick={loadOlderMessages}>Tin nhắn cũ hơn</button>}
          {messages.map(message => message.role.toLowerCase() === "user"
            ? <article key={message.id} aria-label="Bạn" className="smartparking-chat-message flex justify-end">
              <p className="max-w-[86%] whitespace-pre-wrap break-words rounded-2xl rounded-br-sm bg-[var(--primary)] px-3.5 py-2.5 leading-relaxed text-[var(--primary-fg)]">{message.content}</p>
            </article>
            : <article key={message.id} aria-label="Trợ lý" className="smartparking-chat-message flex items-start gap-2.5">
              <span className="flex size-7 shrink-0 items-center justify-center rounded-lg bg-[var(--card)] text-[var(--primary)]"><UntitledIcon name="sparkles" size={15} /></span>
              <div className="min-w-0 max-w-[86%] space-y-2 break-words rounded-2xl rounded-tl-sm bg-[var(--card)] px-3.5 py-2.5 leading-relaxed">
                <p className="whitespace-pre-wrap break-words">{message.content}</p>
                <MessageCards message={message} disabled={!enabled || busy || entryBusy || Boolean(pending) || Boolean(booking)} detail={id => send(`reservation details ${id}`)} select={chooseSite} selectVehicle={chooseVehicle} />
                {message.sources.map(record).filter(source => source.status !== "withdrawn" && typeof source.excerpt === "string").map((source, index) =>
                  <details key={index}><summary>{label(source.title)}</summary><p className="whitespace-pre-wrap break-words">{label(source.excerpt)}</p></details>)}
              </div>
            </article>)}
          {enabled && booking && <article aria-label="Bản nháp đặt chỗ" className="space-y-2 break-words rounded-2xl bg-[var(--card)] p-3">
            <h3 className="font-semibold">Bản nháp đặt chỗ</h3>
            <dl className="space-y-1">
              <div><dt className="inline font-medium">Loại xe: </dt><dd className="inline">{booking.preview.vehicleType === "CAR" ? "Ô tô" : booking.preview.vehicleType === "MOTORCYCLE" ? "Xe máy" : "Chưa nhập"}</dd></div>
              <div><dt className="inline font-medium">Xe: </dt><dd className="inline">{booking.preview.vehicleText ?? "Chưa nhập"}</dd></div>
              <div><dt className="inline font-medium">Bãi: </dt><dd className="inline">{booking.preview.siteText ?? "Chưa nhập"}</dd></div>
              <div><dt className="inline font-medium">Khung giờ: </dt><dd className="inline">{booking.preview.startAt && booking.preview.endAt
                ? `${date(booking.preview.startAt)} – ${date(booking.preview.endAt)} (giờ Việt Nam)`
                : booking.fields.day ? `Ngày ${booking.fields.day.split("-").reverse().join("/")}, chưa rõ giờ`
                  : booking.fields.times ? `${booking.fields.times.start} – ${booking.fields.times.end}, chưa rõ ngày`
                    : "Chưa đủ ngày giờ"}</dd></div>
            </dl>
            <p>{booking.reply}</p>
            <p className="text-xs text-[var(--muted)]">Bản nháp lưu trong phiên chat. Khi đặt chỗ, hãy nhập thông tin trên form để kiểm tra và xác nhận.</p>
            <button type="button" className="min-h-11 underline" onClick={() => {
              stopBookingPreview()
              setNotice("")
            }}>Bỏ bản nháp</button>
          </article>}
          {busy && <p role="status">Đang tải…</p>}
          {selectedSite && <article aria-label="Bãi đã chọn" className="rounded-xl border border-[var(--border)] p-3">
            <p>Đã chọn {selectedSite.name}. Lựa chọn này chưa tạo đặt chỗ.</p>
            <p>Loại xe: {selectedSite.vehicleType === "CAR" ? "Ô tô (CAR)" : "Xe máy — chỉ tìm và xem thông tin"}</p>
            <p>Xe: {selectedSite.vehicleLabel ?? "Chưa chọn — có thể chọn trên form"}</p>
            <p>Khung giờ: {selectedSite.startAt ? date(selectedSite.startAt) : "Chưa chọn giờ đến"} – {selectedSite.endAt ? date(selectedSite.endAt) : "Chưa chọn giờ đi"} (giờ Việt Nam)</p>
            {selectedSite.vehicleType === "CAR" && <fieldset disabled={entryBusy || !enabled} className="space-y-2">
              <legend>Sửa nháp</legend>
              <label className="block">Giờ đến (Việt Nam)<input aria-label="Giờ đến bản nháp" type="datetime-local" className="block min-h-11 max-w-full rounded border border-[var(--border)] bg-[var(--bg)] px-2"
                value={bookingTimeInput(selectedSite.startAt)} onChange={event => editDraft("startAt", event.target.value)} /></label>
              <label className="block">Giờ đi (Việt Nam)<input aria-label="Giờ đi bản nháp" type="datetime-local" className="block min-h-11 max-w-full rounded border border-[var(--border)] bg-[var(--bg)] px-2"
                value={bookingTimeInput(selectedSite.endAt)} onChange={event => editDraft("endAt", event.target.value)} /></label>
              <p>Để đổi bãi, bấm Chọn bãi trong kết quả. Để chọn xe, hỏi “xe của tôi” rồi bấm Chọn xe trên thẻ ô tô.</p>
              <button type="button" disabled={busy || Boolean(pending)} className="min-h-11 underline" onClick={() => {
                if (assistantDraftExpired(selectedSite, generation)) { setNotice("Nháp đã hết hạn 15 phút. Hãy tìm và chọn lại bãi."); return }
                setSelectedVehicle(null)
                setSelectedSite({ ...selectedSite, vehicleId: undefined, vehicleLabel: undefined })
              }}>Bỏ chọn xe</button>
            </fieldset>}
            <p className="text-xs">Nháp có hạn 15 phút từ lúc chọn bãi, không giữ chỗ. Bạn cần tự chọn ô đỗ thật, xem báo giá mới và xác nhận trên form.</p>
            {assistantDraftExpired(selectedSite, generation) && <p role="status">Nháp đã hết hạn. Hãy tìm và chọn lại bãi để xem lại.</p>}
            {selectedSite.vehicleType === "CAR" && <button type="button" disabled={!enabled || busy || entryBusy || Boolean(pending)} className="min-h-11 underline disabled:opacity-50"
              onClick={() => void openSelectedBooking()}>{entryBusy ? "Đang mở…" : openBookingEntry ? "Mở form đặt chỗ" : "Đi tới màn hình tìm bãi"}</button>}
            <button type="button" disabled={entryBusy} className="min-h-11 underline" onClick={() => setSelectedSite(null)}>Bỏ chọn bãi</button>
          </article>}
          {notice && <p role="alert">{notice}</p>}
          {pending && <div className="flex flex-wrap gap-3">
            <button type="button" className="min-h-11 underline" disabled={busy} onClick={() => recover()}>Kiểm tra kết quả</button>
            <button type="button" className="min-h-11 underline" disabled={busy} onClick={() => recover("cancel")}>Hủy yêu cầu</button>
            {canResend && enabled && <button type="button" className="min-h-11 underline" disabled={busy}
              onClick={() => recover("resend")}>Gửi lại cùng mã</button>}
          </div>}
        </div>
        {enabled && !booking && <div className="max-h-36 shrink-0 overflow-y-auto border-t border-[var(--border)] px-4 text-xs">
          <button type="button" className="min-h-11 underline disabled:opacity-50" disabled={locating || busy || Boolean(pending)} onClick={useCurrentLocation}>Dùng vị trí hiện tại</button>
          <details><summary className="cursor-pointer py-2">Chọn vị trí thủ công</summary>
            <div className="flex flex-wrap gap-2 py-2">
              <input aria-label="Vĩ độ" inputMode="decimal" className="min-h-11 w-24 rounded border border-[var(--border)] bg-[var(--bg)] px-2" value={manualLatitude} onChange={event => setManualLatitude(event.target.value)} />
              <input aria-label="Kinh độ" inputMode="decimal" className="min-h-11 w-24 rounded border border-[var(--border)] bg-[var(--bg)] px-2" value={manualLongitude} onChange={event => setManualLongitude(event.target.value)} />
              <button type="button" className="min-h-11 underline" disabled={busy || Boolean(pending)} onClick={useManualLocation}>Dùng vị trí đã chọn</button>
            </div>
          </details>
          {locationNotice && <p role="status" className="pb-2">{locationNotice}</p>}
        </div>}
        {!booking && allowBookingPreview && enabled && <button type="button" className="min-h-11 self-start px-4 text-xs underline disabled:opacity-40"
          disabled={busy || Boolean(pending)} onClick={() => {
            if (active.current || generation !== getAuthSessionGeneration()) return
            setBooking(beginBookingPreview())
            setNotice("")
          }}>Tạo bản nháp</button>}
        <form className="flex shrink-0 items-center gap-2 border-t border-[var(--border)] bg-[var(--bg)] p-3" onSubmit={event => {
          event.preventDefault()
          if (booking) updateBookingPreview()
          else send(input)
        }}>
          <input aria-label={booking ? "Thông tin bản nháp" : "Câu hỏi"} placeholder={booking ? "Nhập thông tin bản nháp…" : "Nhập câu hỏi…"} className="min-h-11 min-w-0 flex-1 rounded-xl border border-[var(--border)] bg-[var(--card)] px-3 text-sm placeholder:text-[var(--muted)] focus-visible:outline-2 focus-visible:outline-[var(--primary)]" maxLength={4000}
            disabled={!enabled || Boolean(pending)} value={booking ? bookingInput : input} onChange={event => {
              if (booking) setBookingInput(event.target.value)
              else setInput(event.target.value)
            }} />
          <button type="submit" aria-label={booking ? "Cập nhật bản nháp" : "Gửi"} className="grid size-11 shrink-0 place-items-center rounded-full bg-[var(--primary)] text-[var(--primary-fg)] hover:opacity-90 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--primary)] disabled:opacity-40" disabled={!enabled || busy || Boolean(pending) || !(booking ? bookingInput : input).trim()}>
            <UntitledIcon name="arrow-right" size={18} />
          </button>
        </form>
      </section>}
  </div>
}
