import { useEffect, useRef, useState, useSyncExternalStore, type FormEvent } from "react"
import { useApp } from "../../../context/AppContext"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { PageHeader } from "../../../components/ui/PageHeader"
import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import { getSessionGeneration, subscribeAuthSession } from "../../../lib/authApi"
import { reservationsApi, type OwnReservation } from "../../../lib/reservationsApi"
import { supportTicketsApi, type GeneralSupportTicket } from "../../../lib/supportTicketsApi"
import { formatStatus } from "../../../lib/formatStatus"
import { FinancialAppeals } from "./FinancialAppeals"
import { ReportedIssues } from "./ReportedIssues"
import "../../../booking-support.css"

const ticketDate = new Intl.DateTimeFormat("en-US", { dateStyle: "medium" })
const bookingDate = new Intl.DateTimeFormat("en-US", { dateStyle: "medium", timeStyle: "short" })

export function DriverSupport() {
  const { user } = useApp()
  const generation = useSyncExternalStore(subscribeAuthSession, getSessionGeneration)
  return user?.role === "driver"
    ? <DriverSupportContent key={`${user.id}:${generation}`} generation={generation} reporterName={user.name} reporterPhone={user.phone ?? ""} />
    : null
}

function DriverSupportContent({ generation, reporterName, reporterPhone }: { generation: number; reporterName: string; reporterPhone: string }) {
  const [tab, setTab] = useState<"tickets" | "reports" | "appeals">("tickets")

  return <div className="driver-support-page">
    <PageHeader title="Support & Tickets" description="Send an issue to the parking team and track their decision here." variant="compact" />
    <div className="mb-4 flex flex-wrap gap-2">
      <button type="button" className={tab === "tickets" ? "btn-primary" : "btn-outline"} aria-pressed={tab === "tickets"} onClick={() => setTab("tickets")}>Support tickets</button>
      <button type="button" className={tab === "reports" ? "btn-primary" : "btn-outline"} aria-pressed={tab === "reports"} onClick={() => setTab("reports")}>Incident reports</button>
      <button type="button" className={tab === "appeals" ? "btn-primary" : "btn-outline"} aria-pressed={tab === "appeals"} onClick={() => setTab("appeals")}>Financial appeals</button>
    </div>
    {tab === "tickets"
      ? <GeneralSupport generation={generation} />
      : tab === "reports"
        ? <ReportedIssues generation={generation} reporterName={reporterName} reporterPhone={reporterPhone} />
        : <FinancialAppeals generation={generation} />}
  </div>
}

function GeneralSupport({ generation }: { generation: number }) {
  const currentSession = () => generation === getSessionGeneration()
  const [bookings, setBookings] = useState<OwnReservation[]>([])
  const [bookingError, setBookingError] = useState("")
  const [tickets, setTickets] = useState<GeneralSupportTicket[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState("")
  const [form, setForm] = useState({ subject: "", message: "" })
  const [sent, setSent] = useState(false)
  const [relatedTo, setRelatedTo] = useState("")
  const [submitting, setSubmitting] = useState(false)
  const [submitError, setSubmitError] = useState("")
  const [thread, setThread] = useState<GeneralSupportTicket | null>(null)
  const [activeTicketId, setActiveTicketId] = useState<string | null>(null)
  const [threadError, setThreadError] = useState("")
  const [reply, setReply] = useState("")
  const [replying, setReplying] = useState(false)
  const idempotencyKey = useRef(crypto.randomUUID())
  const threadRequest = useRef(0)

  async function refreshTickets() {
    setLoading(true)
    setError("")
    try {
      const result = await supportTicketsApi.listMine()
      if (currentSession()) setTickets(result)
    } catch (failure) {
      if (currentSession()) setError(failure instanceof Error ? failure.message : "Could not load your tickets.")
    } finally {
      if (currentSession()) setLoading(false)
    }
  }

  useEffect(() => {
    let active = true
    void refreshTickets()
    void reservationsApi.historyPage(30).then((result) => {
      if (active && currentSession()) setBookings(result)
    }).catch(() => {
      if (active && currentSession()) setBookingError("Could not load recent bookings. Reload the page to try again.")
    })
    return () => { active = false }
  }, [generation])

  const booking = bookings.find((item) => relatedTo === item.reservationId)
  const subject = form.subject.trim()
  const message = form.message.trim()
  const canSubmit = Boolean(booking && subject.length >= 3 && message.length >= 5 && !loading && !submitting)

  function editForm() {
    setSent(false)
    setSubmitError("")
    idempotencyKey.current = crypto.randomUUID()
  }

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (!booking || !canSubmit || !currentSession()) return
    setSubmitting(true)
    setSubmitError("")
    try {
      const created = await supportTicketsApi.create({
        category: "GENERAL_INQUIRY",
        subject,
        description: `Reservation: ${booking.reservationId}\n\n${message}`,
        siteId: booking.siteId,
      }, idempotencyKey.current)
      if (!currentSession()) return
      setTickets((items) => [created, ...items.filter((item) => item.ticketId !== created.ticketId)])
      setSent(true)
      setForm({ subject: "", message: "" })
      setRelatedTo("")
      idempotencyKey.current = crypto.randomUUID()
    } catch (failure) {
      if (currentSession()) setSubmitError(failure instanceof Error ? failure.message : "Could not submit the ticket.")
    } finally {
      if (currentSession()) setSubmitting(false)
    }
  }

  async function openThread(ticketId: string) {
    const requestId = ++threadRequest.current
    setActiveTicketId(ticketId)
    setThreadError("")
    setThread(null)
    setReply("")
    try {
      const result = await supportTicketsApi.getMine(ticketId)
      if (currentSession() && requestId === threadRequest.current) setThread(result)
    } catch (failure) {
      if (currentSession() && requestId === threadRequest.current) {
        setThreadError(failure instanceof Error ? failure.message : "Could not open the conversation.")
      }
    }
  }

  function closeThread() {
    threadRequest.current++
    setActiveTicketId(null)
    setThread(null)
    setThreadError("")
    setReply("")
  }

  async function sendReply(event: FormEvent) {
    event.preventDefault()
    if (!thread || !reply.trim() || replying) return
    const requestId = threadRequest.current
    setReplying(true)
    setThreadError("")
    try {
      const updated = await supportTicketsApi.addDriverMessage(thread.ticketId, reply.trim())
      if (currentSession() && requestId === threadRequest.current) {
        setThread(updated)
        setReply("")
      }
    } catch (failure) {
      if (currentSession() && requestId === threadRequest.current) setThreadError(failure instanceof Error ? failure.message : "Could not send the reply.")
    } finally {
      if (currentSession()) setReplying(false)
    }
  }

  return <div className="driver-support-layout">
    <form className="driver-support-form" onSubmit={submit}>
      <h2>New ticket</h2>
      <p>Describe what happened so the support team can investigate.</p>
      {sent && <div role="status" className="driver-support-success"><UntitledIcon name="check-circle" size={18} />Ticket submitted. You can follow its status below.</div>}
      {submitError && <p role="alert">{submitError}</p>}
      <label htmlFor="driver-ticket-booking">Related booking <span className="required-mark" aria-hidden="true">*</span></label>
      <RoundedSelect id="driver-ticket-booking" name="relatedTo" className="driver-support-select w-full" value={relatedTo} onChange={event => { editForm(); setRelatedTo(event.target.value) }} disabled={submitting} required>
        <option value="" disabled>Select a booking</option>
        {bookings.length > 0 && <optgroup label="Your bookings">
          {bookings.map(item => {
            const start = Date.parse(item.start)
            return <option key={item.reservationId} value={item.reservationId}>
              {item.siteName || item.siteId} · {item.licensePlate || item.reservationId}{Number.isFinite(start) ? ` · ${bookingDate.format(start)}` : ""}
            </option>
          })}
        </optgroup>}
      </RoundedSelect>
      {bookingError && <p role="status">{bookingError}</p>}
      <label htmlFor="driver-ticket-subject">Subject <span className="required-mark" aria-hidden="true">*</span></label>
      <input id="driver-ticket-subject" name="subject" autoComplete="off" className="input" value={form.subject} onChange={event => { editForm(); setForm(current => ({ ...current, subject: event.target.value })) }} placeholder="e.g. Incorrect charge" minLength={3} maxLength={255} disabled={submitting} required />
      <label htmlFor="driver-ticket-message">What happened? <span className="required-mark" aria-hidden="true">*</span></label>
      <textarea id="driver-ticket-message" name="message" autoComplete="off" className="input" rows={5} value={form.message} onChange={event => { editForm(); setForm(current => ({ ...current, message: event.target.value })) }} placeholder="Include the time, location, and what you need help with…" minLength={5} maxLength={3900} disabled={submitting} required />
      <button type="submit" className="btn-primary" disabled={!canSubmit}>{submitting ? "Submitting…" : "Submit ticket"}</button>
    </form>
    <section className="driver-ticket-history" aria-labelledby="driver-ticket-history-title">
      <div className="driver-ticket-history-header">
        <div><h2 id="driver-ticket-history-title">Your tickets</h2><p>Track ticket updates and replies.</p></div>
        <button type="button" className="btn-outline" disabled={loading || submitting} onClick={() => void refreshTickets()}>Refresh</button>
      </div>
      {loading && <p role="status">Loading tickets…</p>}
      {error && <p role="alert">{error}</p>}
      {tickets.length > 0 && <div className="driver-ticket-list">{tickets.map(ticket =>
        <article key={ticket.ticketId} className="driver-ticket-card">
          <div className="driver-ticket-card-head"><div><h3>{ticket.subject}</h3><p>#{ticket.ticketNumber} · {ticketDate.format(new Date(ticket.createdAt))}</p></div><span className="ticket-decision">{formatStatus(ticket.status)}</span></div>
          <p className="driver-ticket-inquiry">{ticket.description}</p>
          {ticket.resolutionNotes && <div className="driver-ticket-response"><strong>Support response</strong><p>{ticket.resolutionNotes}</p></div>}
          <button type="button" className="btn-outline" disabled={replying}
            aria-expanded={activeTicketId === ticket.ticketId} aria-controls={`ticket-thread-${ticket.ticketId}`}
            onClick={() => activeTicketId === ticket.ticketId ? closeThread() : void openThread(ticket.ticketId)}>
            {activeTicketId === ticket.ticketId ? "Hide messages" : "View messages"}
          </button>
          <div id={`ticket-thread-${ticket.ticketId}`} hidden={activeTicketId !== ticket.ticketId}>
            {activeTicketId === ticket.ticketId && <div className="driver-ticket-thread">
              {threadError && <p role="alert">{threadError}</p>}
              {!thread && !threadError && <p role="status">Loading messages…</p>}
              {!thread && threadError && <button type="button" className="btn-outline" onClick={() => void openThread(ticket.ticketId)}>Retry</button>}
              {thread && <>
                {!(thread.messages ?? []).length && <p>No messages yet.</p>}
                {(thread.messages ?? []).map(item => <p key={item.id}><strong>{formatStatus(item.senderRole)}</strong> · {item.message}</p>)}
                {thread.status !== "CLOSED" && <form className="flex flex-wrap gap-2" onSubmit={sendReply}>
                  <input aria-label="Reply" value={reply} onChange={event => setReply(event.target.value)} className="input min-w-0 flex-1" disabled={replying} required />
                  <button type="submit" className="btn-primary" disabled={!reply.trim() || replying}>Send reply</button>
                </form>}
              </>}
            </div>}
          </div>
        </article>
      )}</div>}
      {!loading && !error && !tickets.length && <div className="driver-ticket-empty" role="status">No tickets yet. Your requests will appear here.</div>}
    </section>
  </div>
}
