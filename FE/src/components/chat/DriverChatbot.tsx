import { useEffect, useId, useLayoutEffect, useRef, useState, useSyncExternalStore } from "react"
import { assistantApi, assistantConfigured, type AssistantOrigin, type ChatMessage, type Conversation } from "../../lib/assistantApi"
import { assistantParkingCard, type AssistantSiteSelection } from "../../lib/assistantParkingCard"
import { assistantBookingGuidance, assistantBookingEntryNotice, assistantBookingPayload, assistantDraftExpired, assistantVehicleChoice,
  bookingTimeInput, createAssistantBookingDraft, interpretBookingTurn,
  type AssistantBookingDraft, type AssistantBookingEntryIntent, type AssistantVehicleChoice, type BookingTurn } from "../../lib/assistantBookingPreview"
import { AuthApiError, getAuthSessionGeneration, subscribeAuthSession } from "../../lib/authApi"
import { UntitledIcon } from "../icon/UntitledIcon"
import type { BookingEntryIntent } from "../../roles/driver/booking/bookingEntry"

import { AssistantHistoryPanel } from "./AssistantHistoryPanel"
import { AssistantLocationPicker } from "./AssistantLocationPicker"
import { assistantPlaceAction, assistantPlaceLocale, assistantUsesCurrentLocation, assistantIsParkingSearch, assistantVehicleQuery, assistantSearchWithVehicle } from "../../lib/assistantPlaceSearch"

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
  openBookingEntry?: (intent: AssistantBookingEntryIntent) => Promise<unknown>
  onOpenBooking?: (intent: BookingEntryIntent) => unknown
  bookingBusy?: boolean
}

export function DriverChatbot(props: DriverChatbotProps) {
  const generation = useSyncExternalStore(subscribeAuthSession, getAuthSessionGeneration)
  if (!assistantConfigured) return null
  return <DriverChatSession key={generation} generation={generation} {...props} />
}

function DriverChatSession({ generation, pendingQuestion, onUseQuestion, allowBookingPreview, openBookingEntry: bookingEntry, onOpenBooking, bookingBusy }: DriverChatbotProps & { generation: number }) {
  // Both entry points use the same validated, expiring draft before Booking FE
  // resolves the real registered site and asks the Driver to confirm on its form.
  const openBookingEntry = bookingEntry ?? onOpenBooking
  const [open, setOpen] = useState(false)
  const [enabled, setEnabled] = useState(false)
  const [hasSavedChat, setHasSavedChat] = useState(false)
  const [historyView, setHistoryView] = useState(false)
  const [historyRows, setHistoryRows] = useState<Conversation[]>([])
  const [listCursor, setListCursor] = useState<string | null>(null)
  const [trash, setTrash] = useState(false)
  const [deleteTarget, setDeleteTarget] = useState<Conversation | null>(null)
  const [historicalThrough, setHistoricalThrough] = useState(0)
  const [busy, setBusy] = useState(false)
  const [notice, setNotice] = useState("")
  const [input, setInput] = useState("")
  const [origin, setOrigin] = useState<AssistantOrigin | undefined>()
  const [placeAction, setPlaceAction] = useState<{ query: string } | null>(null)
  const [enteringPlace, setEnteringPlace] = useState(false)
  const [placeLocale, setPlaceLocale] = useState<"vi" | "en">("vi")
  const [needsOrigin, setNeedsOrigin] = useState(false)
  const [gpsRequest, setGpsRequest] = useState(0)
  const [vehicleQuery, setVehicleQuery] = useState<{ message: string; origin?: AssistantOrigin } | null>(null)
  const [locationNote, setLocationNote] = useState<{ afterId: string | null; text: string } | null>(null)
  const composer = useRef<HTMLInputElement>(null)
  const waitingSearch = useRef<string | null>(null)
  const [locationSession, setLocationSession] = useState(0)
  const [, refreshExpiry] = useState(0)
  const [selectedSite, setSelectedSite] = useState<AssistantBookingDraft | null>(null)
  const [selectedVehicle, setSelectedVehicle] = useState<AssistantVehicleChoice | null>(null)
  const openingEntry = useRef(false)
  const [entryBusy, setEntryBusy] = useState(false)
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
  }, [messages, booking, open, locationNote])
  useEffect(() => () => { active.current?.abort() }, [])
  useEffect(() => {
    if (!selectedSite || assistantDraftExpired(selectedSite, generation)) return
    const timer = window.setTimeout(() => refreshExpiry(value => value + 1), Math.max(0, selectedSite.createdAt + 15 * 60_000 - Date.now()))
    return () => window.clearTimeout(timer)
  }, [selectedSite, generation])
  useEffect(() => {
    const closing = wasOpen.current && !open
    wasOpen.current = open
    if (!open) { if (closing) launcher.current?.focus(); return }
    const escape = (event: KeyboardEvent) => {
      if (event.key === "Escape" && !resetDialog.current?.open) {
        event.preventDefault()
        if (historyView) setHistoryView(false)
        else setOpen(false)
      }
    }
    document.addEventListener("keydown", escape)
    return () => document.removeEventListener("keydown", escape)
  }, [open, historyView])
  useEffect(() => {
    if (open && !historyView) composer.current?.focus()
  }, [historyView])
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
          setEnteringPlace(false); setPlaceAction(null); waitingSearch.current = null
          setBooking(null)
          setBookingInput("")
          setSelectedSite(null)
          setSelectedVehicle(null)
          const saved = await assistantApi.conversations(null, controller.signal)
          const recoverable = saved.items.length > 0 ? true
            : (await assistantApi.deletedConversations(null, controller.signal)).items.length > 0
          if (!controller.signal.aborted && generation === getAuthSessionGeneration()) setHasSavedChat(recoverable)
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
  async function loadHistory(id: string, signal: AbortSignal, cursor?: string, reopen = false) {
    const history = await assistantApi.history(id, cursor, signal)
    if (signal.aborted || generation !== getAuthSessionGeneration()) return
    setHasSavedChat(true)
    scrollHeightBeforePrepend.current = cursor ? scroll.current?.scrollHeight ?? null : null
    setMessages(previous => cursor ? [...history.items, ...previous] : history.items)
    setHistoryCursor(history.nextCursor)
    // Older pages use a fixed message snapshot even when their metadata is newer.
    if (cursor) return
    if (reopen || conversation && conversation.id !== history.conversation.id) {
      setHistoricalThrough(history.conversation.revision)
      setBooking(null); setSelectedSite(null); setSelectedVehicle(null)
      setOrigin(undefined); setPlaceAction(null); setEnteringPlace(false); setNeedsOrigin(false); setVehicleQuery(null); setLocationNote(null)
      waitingSearch.current = null; setLocationSession(value => value + 1)
    }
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
    setOpen(true)
    setHistoryView(false)
    if (conversation) return
    void run(async signal => {
      const page = await assistantApi.conversations(null, signal)
      if (signal.aborted || generation !== getAuthSessionGeneration()) return
      const current = page.items[0]
      if (!current) {
        if (conversation) resetConversation()
      } else if (!pending || pending.conversationId !== current.id) await loadHistory(current.id, signal, undefined, true)
    })
  }
  function send(text: string, selectedOrigin?: AssistantOrigin) {
    if (!enabled || active.current || openingEntry.current || pending || !text.trim() || generation !== getAuthSessionGeneration()) return
    const guidance = assistantBookingGuidance(text)
    if (guidance) { setNotice(guidance); setInput(""); return }
    if (!selectedOrigin && waitingSearch.current && assistantUsesCurrentLocation(text) && !assistantIsParkingSearch(text)) { askForGps(); setInput(""); return }
    const searchOrigin = selectedOrigin ? { ...selectedOrigin } : !assistantUsesCurrentLocation(text) && origin ? { ...origin } : undefined
    waitingSearch.current = null
    setPlaceAction(null)
    setEnteringPlace(false)
    setNeedsOrigin(false)
    setVehicleQuery(null)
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
        if (signal.aborted || generation !== getAuthSessionGeneration()) return
        applySearchCompletion(result, original)
        if (result.state !== "completed") setNotice("Yêu cầu đã kết thúc mà không có câu trả lời.")
      }
    })
  }
  function applySearchCompletion(result: Awaited<ReturnType<typeof assistantApi.send>>, original?: PendingRequest["original"]) {
    if (result.state !== "completed" || !result.answer) return
    const action = result.answer.actions.map(assistantPlaceAction).find(Boolean)
    const vehicle = result.answer.actions.map(assistantVehicleQuery).find(Boolean)
    if (vehicle) { setVehicleQuery({ message: vehicle, origin: original?.origin }); return }
    if (action) { waitingSearch.current = action.searchMessage; setPlaceLocale(assistantPlaceLocale(action.searchMessage, conversation?.locale === "en" ? "en" : "vi")); setPlaceAction(action); setEnteringPlace(true); setNeedsOrigin(true) }
    else if (result.answer.outcome === "clarification" && original && !original.origin && assistantIsParkingSearch(original.message)) {
      waitingSearch.current = original.message; setNeedsOrigin(true); setPlaceLocale(assistantPlaceLocale(original.message))
      if (assistantUsesCurrentLocation(original.message)) askForGps()
    }
  }
  function askForGps() { setNeedsOrigin(true); setEnteringPlace(false); setPlaceAction(null); setGpsRequest(value => value + 1) }
  function requestPlace() {
    if (busy || pending) return
    setEnteringPlace(true); setPlaceAction(null); setInput(""); setNotice("")
    showLocationNotice(placeLocale === "en" ? "Which place? Type it in the message box below." : "Bạn muốn tìm quanh đâu? Nhập tên địa điểm vào ô chat bên dưới nhé.")
    composer.current?.focus({ preventScroll: true })
  }
  function cancelPlace() {
    setEnteringPlace(false); setPlaceAction(null); waitingSearch.current = null; setInput(""); setNotice("")
    setNeedsOrigin(false)
    setLocationNote(null)
    composer.current?.focus({ preventScroll: true })
  }
  function submitPlace() {
    const query = input.trim()
    if (!enabled || busy || pending || !query) return
    if (query.length > 100) { setNotice(conversation?.locale === "en" ? "Enter a place of at most 100 characters." : "Hãy nhập tên địa điểm tối đa 100 ký tự."); return }
    // Place-only input stays in the browser; only the sanitized pending search is sent after selection.
    setPlaceAction({ query }); setInput(""); setNotice("")
  }
  function showLocationNotice(text: string) {
    setLocationNote(text ? { afterId: messages.at(-1)?.id ?? null, text } : null)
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
        if (signal.aborted || generation !== getAuthSessionGeneration()) return
        applySearchCompletion(result, pending.original)
        if (result.state !== "completed") setNotice("Yêu cầu đã kết thúc mà không có câu trả lời.")
      }
    })
  }
  function resetConversation() {
    setConversation(null)
    setHistoricalThrough(0)
    setInput("")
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
    setVehicleQuery(null)
    setNeedsOrigin(false)
    setLocationNote(null)
    setPlaceAction(null)
    setEnteringPlace(false)
    waitingSearch.current = null
    setLocationSession(value => value + 1)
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
    if (!enabled || !selectedSite || bookingBusy || openingEntry.current || active.current || pending || generation !== getAuthSessionGeneration()) return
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
      if (generation === getAuthSessionGeneration()) setNotice(bookingEntry
        ? assistantBookingEntryNotice(result)
        : "Yêu cầu đã được chuyển tới màn hình đặt chỗ. Hãy xem kết quả hoặc cảnh báo tại đó, kiểm tra thông tin và tự xác nhận. Chat chưa tạo đặt chỗ.")
    } catch {
      if (generation === getAuthSessionGeneration()) setNotice(assistantBookingEntryNotice("site_lookup_failed"))
    } finally {
      openingEntry.current = false
      if (generation === getAuthSessionGeneration()) setEntryBusy(false)
    }
  }

  async function readConversationList(signal: AbortSignal, deleted: boolean, cursor?: string) {
    const page = deleted ? await assistantApi.deletedConversations(cursor, signal) : await assistantApi.conversations(cursor, signal)
    if (signal.aborted || generation !== getAuthSessionGeneration()) return
    setHistoryRows(previous => cursor ? [...previous, ...page.items.filter(row => !previous.some(old => old.id === row.id))] : page.items)
    setListCursor(page.nextCursor)
    // An empty live page does not mean the account has no recoverable deleted chats.
    // Availability discovery checks both lists; ordinary navigation must not hide Restore.
    if (page.items.length > 0) setHasSavedChat(true)
  }
  function showHistory(deleted = false, cursor?: string) {
    if (busy || active.current) return
    setHistoryView(true)
    setTrash(deleted)
    if (!cursor) { setHistoryRows([]); setListCursor(null) }
    void run(signal => readConversationList(signal, deleted, cursor), "Không tải được lịch sử. Bạn có thể thử lại.")
  }
  function createConversation() {
    if (!enabled || busy || active.current) return
    const attempt = creation.current ??= { id: crypto.randomUUID(), locale: "vi" }
    void run(async signal => {
      const created = await assistantApi.create(attempt.id, attempt.locale, signal)
      if (signal.aborted || generation !== getAuthSessionGeneration()) return
      resetConversation()
      setConversation(created)
      setHasSavedChat(true)
      setHistoryView(false)
    }, "Chưa xác nhận được việc tạo chat mới. Chat cũ vẫn được giữ; hãy tải lại lịch sử hoặc thử lại.")
  }
  function selectConversation(row: Conversation) {
    void run(async signal => {
      await loadHistory(row.id, signal, undefined, true)
      if (!signal.aborted && generation === getAuthSessionGeneration()) { setHistoryView(false); setInput("") }
    }, "Không mở được chat. Hãy tải lại danh sách và thử lại.")
  }
  function confirmReset() {
    if (!deleteTarget) return
    const id = deleteTarget.id
    void run(async signal => {
      await assistantApi.reset(id, signal)
      if (signal.aborted || generation !== getAuthSessionGeneration()) return
      if (conversation?.id === id) resetConversation()
      setHasSavedChat(true)
      setDeleteTarget(null)
      await readConversationList(signal, false)
    }, "Chưa xác nhận được việc xóa chat. Hãy tải lại danh sách trước khi thử lại.")
  }
  function restoreConversation(row: Conversation) {
    void run(async signal => {
      await assistantApi.restore(row.id, signal)
      if (signal.aborted || generation !== getAuthSessionGeneration()) return
      setHasSavedChat(true)
      await readConversationList(signal, true)
      if (!signal.aborted) setNotice("Đã khôi phục chat. Bạn có thể mở lại trong Lịch sử.")
    }, "Không khôi phục được chat. Có thể đã qua hạn 7 ngày; hãy tải lại danh sách.")
  }

  if (!open && !enabled && !hasSavedChat) return null
  const locationMessage = locationNote && <article aria-label="Thông báo vị trí" className="flex items-start gap-2.5 py-2">
    <span className="flex size-7 shrink-0 items-center justify-center rounded-lg bg-[var(--card)] text-[var(--primary)]"><UntitledIcon name="sparkles" size={15} /></span>
    <p role="status" className="max-w-[86%] break-words rounded-2xl rounded-tl-sm bg-[var(--card)] px-3.5 py-2.5 text-sm">{locationNote.text}</p>
  </article>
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
            <p className="hidden truncate text-[11px] text-[var(--muted)] sm:block">Mình có thể giúp gì?</p>
          </div>
          <button type="button" aria-label="Lịch sử" title="Lịch sử chat" disabled={busy} onClick={() => showHistory()}
            className="flex min-h-11 items-center rounded-full px-2 text-xs text-[var(--muted)] hover:bg-[var(--card)] focus-visible:outline-2 focus-visible:outline-[var(--primary)] disabled:opacity-40">Lịch sử</button>
          <button type="button" aria-label="Đóng" onClick={() => setOpen(false)}
            className="grid size-11 shrink-0 place-items-center rounded-full text-[var(--muted)] hover:bg-[var(--card)] focus-visible:outline-2 focus-visible:outline-[var(--primary)]">
            <UntitledIcon name="x" size={17} />
          </button>
        </header>
        <dialog ref={resetDialog} aria-labelledby={resetTitle} aria-describedby={`${resetTitle}-description`} className="fixed inset-0 m-auto w-[min(24rem,calc(100vw-2rem))] rounded-2xl border border-[var(--border)] bg-[var(--bg)] p-5 text-[var(--fg)] backdrop:bg-black/45"
          onClose={event => { if (event.currentTarget.returnValue === "reset") confirmReset() }}>
          <h3 id={resetTitle} className="text-base font-semibold">Xóa {deleteTarget?.title}?</h3>
          <p id={`${resetTitle}-description`} className="mt-2 text-sm leading-relaxed">Chat sẽ chuyển vào Đã xóa gần đây. Bạn có thể khôi phục trong 7 ngày; sau đó chat đến hạn xóa vĩnh viễn, trừ khi có yêu cầu lưu giữ.</p>
          <form method="dialog" className="mt-5 flex flex-wrap justify-end gap-2">
            <button type="submit" value="keep" autoFocus className="btn-outline min-h-11">Giữ lại</button>
            <button type="submit" value="reset" className="btn-primary min-h-11">Xóa chat</button>
          </form>
        </dialog>
        {historyView ? <AssistantHistoryPanel rows={historyRows} currentId={conversation?.id} trash={trash} busy={busy} enabled={enabled}
          hasMore={Boolean(listCursor)} notice={notice} back={() => { setHistoryView(false); setNotice("") }} create={createConversation}
          toggleTrash={() => showHistory(!trash)} more={() => listCursor && showHistory(trash, listCursor)} retry={() => showHistory(trash)}
          select={selectConversation} restore={restoreConversation} remove={row => {
            setDeleteTarget(row)
            if (!resetDialog.current) return
            resetDialog.current.returnValue = ""
            resetDialog.current.showModal()
          }} /> : <>
        <div ref={scroll} className="min-h-0 flex-1 space-y-4 overflow-y-auto px-4 py-4 text-sm" aria-live="polite" aria-relevant="additions text"
          onScroll={event => {
            const area = event.currentTarget
            if (area.scrollTop <= 16 && area.scrollHeight > area.clientHeight) loadOlderMessages()
          }}>
          {historicalThrough > 0 && <p className="text-xs text-[var(--muted)]">Tin nhắn trước đây. Giá, chỗ trống và lựa chọn cũ cần được tìm và kiểm tra lại.</p>}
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
          {!locationNote?.afterId && locationMessage}
          {messages.map(message => <div key={message.id}>{message.role.toLowerCase() === "user"
            ? <article key={message.id} aria-label="Bạn" className="smartparking-chat-message flex justify-end">
              <p className="max-w-[86%] whitespace-pre-wrap break-words rounded-2xl rounded-br-sm bg-[var(--primary)] px-3.5 py-2.5 leading-relaxed text-[var(--primary-fg)]">{message.content}</p>
            </article>
            : <article key={message.id} aria-label="Trợ lý" className="smartparking-chat-message flex items-start gap-2.5">
              <span className="flex size-7 shrink-0 items-center justify-center rounded-lg bg-[var(--card)] text-[var(--primary)]"><UntitledIcon name="sparkles" size={15} /></span>
              <div className="min-w-0 max-w-[86%] space-y-2 break-words rounded-2xl rounded-tl-sm bg-[var(--card)] px-3.5 py-2.5 leading-relaxed">
                <p className="whitespace-pre-wrap break-words">{message.content}</p>
                <MessageCards message={message} disabled={message.sequence <= historicalThrough || !enabled || busy || entryBusy || bookingBusy || Boolean(pending) || Boolean(booking)} detail={id => send(`reservation details ${id}`)} select={chooseSite} selectVehicle={chooseVehicle} />
                {message.sources.map(record).filter(source => source.status !== "withdrawn" && typeof source.excerpt === "string").map((source, index) =>
                  <details key={index}><summary>{label(source.title)}</summary><p className="whitespace-pre-wrap break-words">{label(source.excerpt)}</p></details>)}
              </div>
            </article>}{locationNote?.afterId === message.id && locationMessage}</div>)}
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
            {selectedSite.vehicleType === "CAR" && <fieldset disabled={entryBusy || bookingBusy || !enabled} className="space-y-2">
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
            {assistantDraftExpired(selectedSite, generation) && <div role="status"><p>Nháp đã hết hạn. Hãy tìm và chọn lại bãi để xem lại.</p><button type="button" className="min-h-11 underline" onClick={() => { setSelectedSite(null); send("tìm bãi ô tô") }}>Tạo lại nháp</button></div>}
            {selectedSite.vehicleType === "CAR" && <button type="button" disabled={!enabled || busy || entryBusy || bookingBusy || Boolean(pending) || assistantDraftExpired(selectedSite, generation)} className="min-h-11 underline disabled:opacity-50"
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
        {enabled && vehicleQuery && <div aria-label="Chọn loại xe để tìm bãi" className="flex flex-wrap gap-2 pl-9">
          {(["CAR", "MOTORCYCLE"] as const).map(type => <button key={type} type="button" disabled={busy || Boolean(pending)} className="min-h-11 rounded-full border border-[var(--border)] px-3 text-xs disabled:opacity-50"
            onClick={() => send(assistantSearchWithVehicle(vehicleQuery.message, type), vehicleQuery.origin)}>{type === "CAR" ? "Ô tô" : "Xe máy"}</button>)}
        </div>}
        {enabled && !booking && <AssistantLocationPicker key={locationSession} disabled={busy || Boolean(pending)} action={placeAction}
          needsOrigin={needsOrigin} gpsRequest={gpsRequest}
          enteringPlace={enteringPlace} onRequestPlace={requestPlace} onCancelPlace={cancelPlace}
          onNotice={showLocationNotice} locale={placeLocale} onSelect={(selected, name) => {
            if (generation !== getAuthSessionGeneration()) return
            setOrigin(selected)
            setEnteringPlace(false); setPlaceAction(null); setNeedsOrigin(false)
            const resume = waitingSearch.current
            if (resume) send(resume, selected)
            showLocationNotice(`${placeLocale === "en" ? "Searching around: " : "Đang tìm quanh: "}${name}`)
          }} />}
        </div>
        <form className="flex shrink-0 items-center gap-2 border-t border-[var(--border)] bg-[var(--bg)] p-3" onSubmit={event => {
          event.preventDefault()
          if (booking) updateBookingPreview()
          else if ((enteringPlace || needsOrigin) && !assistantIsParkingSearch(input)) {
            if (waitingSearch.current && assistantUsesCurrentLocation(input)) { askForGps(); setInput("") }
            else submitPlace()
          }
          else send(input)
        }}>
          <input ref={composer} aria-label={booking ? "Thông tin bản nháp" : "Câu hỏi"} placeholder={booking ? "Nhập thông tin bản nháp…" : enteringPlace ? "Nhập địa điểm (vd: Vincom Lê Văn Việt)…" : "Nhập câu hỏi…"} className="min-h-11 min-w-0 flex-1 rounded-xl border border-[var(--border)] bg-[var(--card)] px-3 text-sm placeholder:text-[var(--muted)] focus-visible:outline-2 focus-visible:outline-[var(--primary)]" maxLength={4000}
            disabled={!enabled || Boolean(pending)} value={booking ? bookingInput : input} onChange={event => {
              if (booking) setBookingInput(event.target.value)
              else setInput(event.target.value)
            }} />
          <button type="submit" aria-label={booking ? "Cập nhật bản nháp" : "Gửi"} className="grid size-11 shrink-0 place-items-center rounded-full bg-[var(--primary)] text-[var(--primary-fg)] hover:opacity-90 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--primary)] disabled:opacity-40" disabled={!enabled || busy || Boolean(pending) || !(booking ? bookingInput : input).trim()}>
            <UntitledIcon name="arrow-right" size={18} />
          </button>
        </form>
        </>}
      </section>}
  </div>
}
