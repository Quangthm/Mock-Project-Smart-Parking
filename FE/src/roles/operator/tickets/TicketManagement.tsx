import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import { useEffect, useState, useMemo, useRef } from "react"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { PageHeader } from "../../../components/ui/PageHeader"
import type { SupportTicket } from "../../../lib/types"
import { supportTicketsApi, type GeneralSupportTicket, type SupportTicketMessageItem } from "../../../lib/supportTicketsApi"
import { formatStatus } from "../../../lib/formatStatus"
import { showUiToast } from "../../../lib/uiToast"
import { formatTicketDecision, ticketPresentation } from "../../../lib/ticketPresentation"
import { SiteAppealsReviewPanel } from "./SiteAppealsReviewPanel"
import { ReportedIssuesPanel } from "./ReportedIssuesPanel"
import "../../../booking-support.css"

type SiteTicket = SupportTicket & Pick<GeneralSupportTicket, "ticketNumber"> & { serverStatus: GeneralSupportTicket["status"] }

const statusGroup: Record<GeneralSupportTicket["status"], SupportTicket["status"]> = {
  OPEN: "open",
  IN_PROGRESS: "in-progress",
  WAITING_FOR_CUSTOMER: "in-progress",
  RESOLVED: "resolved",
  CLOSED: "resolved",
}

function toSiteTicket(ticket: GeneralSupportTicket): SiteTicket {
  const bookingId = /^Reservation: ([0-9a-f-]{36})(?:\r?\n|$)/i.exec(ticket.description)?.[1]
  return {
    id: ticket.ticketId,
    ticketNumber: ticket.ticketNumber,
    userId: ticket.requesterId,
    userName: ticket.requesterId,
    subject: ticket.subject,
    message: ticket.description,
    bookingId,
    status: statusGroup[ticket.status],
    serverStatus: ticket.status,
    resolutionNote: ticket.resolutionNotes ?? undefined,
    createdAt: ticket.createdAt,
  }
}

function statusLabel(ticket: SiteTicket) {
  const presentation = ticketPresentation(ticket)
  return presentation.decision ? presentation.statusLabel : formatStatus(ticket.serverStatus)
}

export function TicketManagement({ siteId }: { siteId: string }) {
  return <SiteTicketManagement key={siteId} siteId={siteId} />
}

function SiteTicketManagement({ siteId }: { siteId: string }) {
  const [tickets, setTickets] = useState<SiteTicket[]>([])
  const [refreshVersion, setRefreshVersion] = useState(0)
  const [loaded, setLoaded] = useState(false)
  const [loading, setLoading] = useState(true)
  const [showCases, setShowCases] = useState(false)
  const [showReportedIssues, setShowReportedIssues] = useState(false)
  const [loadError, setLoadError] = useState("")
  const [busyTicketId, setBusyTicketId] = useState<string | null>(null)

  const [searchQuery, setSearchQuery] = useState("")
  const [statusFilter, setStatusFilter] = useState<"all" | "open" | "in-progress" | "resolved" | "approved" | "rejected">("all")
  const [selectedTicketId, setSelectedTicketId] = useState<string | null>(null)
  const selectedTicket = tickets.find(ticket => ticket.id === selectedTicketId)
  const [messages, setMessages] = useState<SupportTicketMessageItem[] | null>(null)
  const [messageError, setMessageError] = useState("")
  const [reply, setReply] = useState("")
  const [threadVersion, setThreadVersion] = useState(0)
  const [decision, setDecision] = useState<"approved" | "rejected">("approved")
  const [decisionReason, setDecisionReason] = useState("")
  const [decisionDetail, setDecisionDetail] = useState("")
  const [actionFeedback, setActionFeedback] = useState<string | null>(null)
  const dialogRef = useRef<HTMLDivElement>(null)
  const closeRef = useRef<HTMLButtonElement>(null)
  const returnFocusRef = useRef<HTMLElement | null>(null)
  const mounted = useRef(false)

  useEffect(() => {
    mounted.current = true
    return () => { mounted.current = false }
  }, [])

  useEffect(() => {
    if (!selectedTicketId) return
    let active = true
    setMessages(null)
    setMessageError("")
    void supportTicketsApi.getStaff(selectedTicketId).then(result => {
      if (active) setMessages(result.messages ?? [])
    }).catch(error => {
      if (active) setMessageError(error instanceof Error ? error.message : "Could not load ticket messages.")
    })
    return () => { active = false }
  }, [selectedTicketId, threadVersion])

  useEffect(() => {
    if (!selectedTicket) return
    returnFocusRef.current = document.activeElement instanceof HTMLElement ? document.activeElement : null
    closeRef.current?.focus()
    return () => returnFocusRef.current?.focus()
  }, [selectedTicket?.id])

  function handleDialogKeyDown(event: React.KeyboardEvent<HTMLDivElement>) {
    if (event.key === "Escape") { if (!busyTicketId) setSelectedTicketId(null); return }
    if (event.key !== "Tab") return
    const controls = dialogRef.current?.querySelectorAll<HTMLElement>('button:not(:disabled), input:not(:disabled), textarea:not(:disabled)')
    if (!controls?.length) return
    const first = controls[0]
    const last = controls[controls.length - 1]
    if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last.focus() }
    else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first.focus() }
  }

  function openTicket(ticket: SiteTicket) {
    setSelectedTicketId(ticket.id)
    setMessages(null)
    setMessageError("")
    setReply("")
    setDecision("approved")
    setDecisionReason("")
    setDecisionDetail("")
  }

  useEffect(() => {
    if (!siteId) {
      setTickets([])
      setLoadError("No assigned parking site is available.")
      setLoading(false)
      return
    }
    let active = true
    setLoading(true)
    setLoadError("")
    supportTicketsApi.listStaff({ siteId })
      .then((result) => {
        if (active) {
          setTickets(result.map(toSiteTicket).sort((a, b) => b.createdAt.localeCompare(a.createdAt)))
          setLoaded(true)
        }
      })
      .catch((error: unknown) => {
        if (active) {
          setLoadError(error instanceof Error ? error.message : "Could not load support tickets.")
        }
      })
      .finally(() => {
        if (active) setLoading(false)
      })
    return () => {
      active = false
    }
  }, [siteId, refreshVersion])

  async function updateTicket(
    ticket: SiteTicket,
    status: "IN_PROGRESS" | "RESOLVED",
    note?: string,
    ticketDecision?: "approved" | "rejected",
  ) {
    if (!siteId || busyTicketId || loading) return
    setBusyTicketId(ticket.id)
    setLoadError("")
    try {
      const updated = toSiteTicket(await supportTicketsApi.updateStatus(ticket.id, status, note))
      if (!mounted.current) return
      setTickets((current) => current.map((item) => item.id === ticket.id ? updated : item))
      const feedback = `Ticket #${ticket.ticketNumber} ${ticketDecision || `updated to ${formatStatus(updated.serverStatus)}`}.`
      setActionFeedback(feedback)
      showUiToast("Ticket updated", feedback)
      setDecisionReason("")
      setDecisionDetail("")
    } catch (error) {
      if (!mounted.current) return
      const message = error instanceof Error ? error.message : "Could not update the support ticket."
      setLoadError(message)
      showUiToast("Ticket not updated", message, "error")
    } finally {
      if (mounted.current) setBusyTicketId(null)
    }
  }

  async function sendReply(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const message = reply.trim()
    if (!selectedTicket || !message || busyTicketId || loading) return
    setBusyTicketId(selectedTicket.id)
    setMessageError("")
    try {
      const result = await supportTicketsApi.addStaffMessage(selectedTicket.id, message)
      if (!mounted.current) return
      setMessages(result.messages ?? [])
      setTickets(current => current.map(ticket => ticket.id === result.ticketId ? toSiteTicket(result) : ticket))
      setReply("")
    } catch (error) {
      if (mounted.current) setMessageError(error instanceof Error ? error.message : "Could not send the reply.")
    } finally {
      if (mounted.current) setBusyTicketId(null)
    }
  }

  const TICKET_STATUS_FILTER_PREDICATES: Record<string, (t: SupportTicket) => boolean> = {
    approved: (t) => ticketPresentation(t).decision === "approved",
    rejected: (t) => ticketPresentation(t).decision === "rejected",
    open: (t) => t.status === "open",
    "in-progress": (t) => t.status === "in-progress",
    resolved: (t) => t.status === "resolved",
  }

  // Filtered tickets
  const filteredTickets = useMemo(() => {
    return tickets.filter((t) => {
      if (statusFilter !== "all") {
        const predicate = TICKET_STATUS_FILTER_PREDICATES[statusFilter]
        if (predicate && !predicate(t)) return false
      }
      if (searchQuery.trim()) {
        const q = searchQuery.trim().toLowerCase()
        const matchSubject = t.subject.toLowerCase().includes(q)
        const matchMessage = t.message.toLowerCase().includes(q)
        const matchDriver = t.userName.toLowerCase().includes(q)
        const matchId = t.id.toLowerCase().includes(q) || t.ticketNumber.toLowerCase().includes(q)
        const matchBooking = t.bookingId ? t.bookingId.toLowerCase().includes(q) : false
        if (!matchSubject && !matchMessage && !matchDriver && !matchId && !matchBooking) {
          return false
        }
      }
      return true
    })
  }, [tickets, statusFilter, searchQuery])

  const openCount = tickets.filter((t) => t.status === "open").length
  const inProgressCount = tickets.filter((t) => t.status === "in-progress").length
  const resolvedCount = tickets.filter((t) => t.status === "resolved").length

  return (
    <div className="operator-ticket-management space-y-6">
      <PageHeader title="Support Ticket Management" description="Review, investigate, and resolve support requests submitted by drivers." actions={
        <button type="button" className="btn-outline" disabled={!siteId || loading || busyTicketId !== null}
          onClick={() => { setLoading(true); setRefreshVersion(value => value + 1) }}>Refresh</button>
      } />
      {siteId && <details className="card p-4" onToggle={event => setShowReportedIssues(event.currentTarget.open)}>
        <summary className="cursor-pointer font-semibold">Driver incident reports</summary>
        {showReportedIssues && <div className="mt-4"><ReportedIssuesPanel siteId={siteId} /></div>}
      </details>}
      {siteId && <details className="card p-4" onToggle={event => setShowCases(event.currentTarget.open)}>
        <summary className="cursor-pointer font-semibold">Financial appeals</summary>
        {showCases && <div className="mt-4"><SiteAppealsReviewPanel siteId={siteId} showSupport={false} /></div>}
      </details>}

      {/* Feedback Banner */}
      {loadError && (
        <div role="alert" className="rounded-xl border border-red-500/30 bg-red-500/10 p-3.5 text-xs text-red-600">
          {loadError}
        </div>
      )}
      {loading && (
        <div role="status" className="sr-only">
          Loading support tickets…
        </div>
      )}
      {actionFeedback && (
        <div role="status" className="flex items-center justify-between rounded-xl border border-green-500/30 bg-green-500/10 p-3.5 text-base sm:text-sm text-[var(--available)] font-medium">
          <div className="flex items-center gap-2">
            <UntitledIcon name="check-circle" size={16} />
            <span>{actionFeedback}</span>
          </div>
          <button
            type="button"
            className="hover:underline font-semibold"
            onClick={() => setActionFeedback(null)}
          >
            Dismiss
          </button>
        </div>
      )}

      {/* Counter Cards */}
      <div className="grid gap-3 sm:grid-cols-3">
        <button
          type="button"
          onClick={() => setStatusFilter("open")}
          className={`rounded-xl border p-4 text-left transition-colors ${
            statusFilter === "open"
              ? "border-blue-500 bg-blue-500/5 ring-1 ring-blue-500"
              : "border-[var(--border)] bg-[var(--card)] hover:border-[var(--primary)]"
          }`}
        >
          <div className="flex items-center justify-between text-base sm:text-sm font-semibold text-[var(--primary)]">
            <span>Awaiting Review (Open)</span>
            <span className="h-2 w-2 rounded-full bg-blue-500" />
          </div>
          <div className="mt-2 text-2xl font-bold text-[var(--fg)]">{loaded ? openCount : "—"}</div>
        </button>

        <button
          type="button"
          onClick={() => setStatusFilter("in-progress")}
          className={`rounded-xl border p-4 text-left transition-colors ${
            statusFilter === "in-progress"
              ? "border-amber-500 bg-amber-500/5 ring-1 ring-amber-500"
              : "border-[var(--border)] bg-[var(--card)] hover:border-[var(--primary)]"
          }`}
        >
          <div className="flex items-center justify-between text-base sm:text-sm font-semibold text-[var(--pending)]">
            <span>In Progress</span>
            <span className="h-2 w-2 rounded-full bg-amber-500" />
          </div>
          <div className="mt-2 text-2xl font-bold text-[var(--fg)]">{loaded ? inProgressCount : "—"}</div>
        </button>

        <button
          type="button"
          onClick={() => setStatusFilter("resolved")}
          className={`rounded-xl border p-4 text-left transition-colors ${
            statusFilter === "resolved"
              ? "border-green-500 bg-green-500/5 ring-1 ring-green-500"
              : "border-[var(--border)] bg-[var(--card)] hover:border-[var(--primary)]"
          }`}
        >
          <div className="flex items-center justify-between text-base sm:text-sm font-semibold text-[var(--available)]">
            <span>Decided / Resolved</span>
            <span className="h-2 w-2 rounded-full bg-green-500" />
          </div>
          <div className="mt-2 text-2xl font-bold text-[var(--fg)]">{loaded ? resolvedCount : "—"}</div>
        </button>
      </div>

      {/* Search & Filter Bar */}
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--border)] bg-[var(--card)] p-4">
        <div className="flex flex-wrap items-center gap-2 flex-1">
          <label className="sr-only" htmlFor="operator-ticket-search">Search support tickets</label>
          <input
            id="operator-ticket-search"
            name="ticketSearch"
            autoComplete="off"
            className="sp-search-input w-full px-3 sm:w-64"
            placeholder="Search tickets by subject, driver, or ID…"
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
          />

          <RoundedSelect
            aria-label="Filter ticket status"
            className="rounded-lg border border-[var(--border)] bg-[var(--bg)] px-3 py-1.5 text-xs text-[var(--fg)] outline-none focus:border-[var(--primary)]"
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value as typeof statusFilter)}
          >
            <option value="all">All Ticket Statuses</option>
            <option value="open">Open Only</option>
            <option value="in-progress">In Progress</option>
            <option value="resolved">Decided / Resolved</option>
            <option value="approved">Approved</option>
            <option value="rejected">Rejected</option>
          </RoundedSelect>
        </div>

        <span className="text-xs text-[var(--muted)]">
          {loaded ? `Showing ${filteredTickets.length} tickets` : loading ? "Loading tickets…" : "Tickets unavailable"}
        </span>
      </div>

      {/* Ticket Cards List */}
      <div className="space-y-3">
        {!loading && loaded && filteredTickets.length === 0 ? (
          <div className="rounded-xl border border-dashed border-[var(--border)] p-8 text-center text-xs text-[var(--muted)]">
            No support tickets found matching the filter criteria.
          </div>
        ) : (
          filteredTickets.map((ticket) => (
            <article
              key={ticket.id}
              className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-4 transition-colors hover:border-[var(--primary)]/60"
            >
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="space-y-1">
                  <div className="flex items-center gap-2">
                    <span className="font-mono text-xs font-semibold text-[var(--primary)]">
                      #{ticket.ticketNumber}
                    </span>
                    <h2 className="font-bold text-sm text-[var(--fg)]">
                      {ticket.subject}
                    </h2>
                  </div>
                  <p className="text-xs text-[var(--muted)]">
                    Driver ID <strong className="text-[var(--fg)] break-all">{ticket.userId}</strong> ·{" "}
                    {new Date(ticket.createdAt).toLocaleString()}
                  </p>
                </div>

                <div className="flex items-center gap-2">
                  {ticket.bookingId && (
                    <span className="rounded bg-[var(--bg)] border border-[var(--border)] px-2 py-0.5 text-xs font-mono font-medium text-[var(--muted)]">
                      Booking #{ticket.bookingId}
                    </span>
                  )}
                  <span
                    className={`ticket-decision is-${ticketPresentation(ticket).decision || ticket.status}`}
                  >
                    {statusLabel(ticket)}
                  </span>
                </div>
              </div>

              <p className="mt-3 text-xs text-[var(--fg)] line-clamp-2 leading-relaxed">
                  {ticketPresentation(ticket).inquiry}
              </p>

              <div className="mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-[var(--border)] pt-3">
                <button
                  type="button"
                  className="btn-outline text-xs py-1 px-3"
                  onClick={() => openTicket(ticket)}
                >
                  View details
                </button>

                <div className="flex min-w-0 flex-wrap items-center gap-2">
                  {ticket.status === "open" && (
                    <button
                      type="button"
                      className="btn-outline min-h-11 justify-center text-center"
                      disabled={loading || busyTicketId !== null}
                      onClick={() => void updateTicket(ticket, "IN_PROGRESS")}
                    >
                      Start Investigation
                    </button>
                  )}
                  {ticket.status !== "resolved" && (
                    <button
                      type="button"
                      className="btn-primary min-h-11 justify-center text-center"
                      disabled={busyTicketId !== null}
                      onClick={() => openTicket(ticket)}
                    >
                      Review ticket
                    </button>
                  )}
                </div>
              </div>
            </article>
          ))
        )}
      </div>

      {/* MODAL: Ticket Detail & Resolution */}
      {selectedTicket && (
        <div
          role="presentation"
          className="fixed inset-0 z-50 flex items-center justify-center bg-black/60 p-3 backdrop-blur-sm sm:p-4"
          onMouseDown={(e) => e.target === e.currentTarget && !busyTicketId && setSelectedTicketId(null)}
        >
          <div
            ref={dialogRef}
            role="dialog"
            aria-modal="true"
            aria-labelledby="ticket-modal-title"
            onKeyDown={handleDialogKeyDown}
            className="flex max-h-[80dvh] w-full max-w-md flex-col overflow-hidden rounded-2xl border border-[var(--border)] bg-[var(--card)] text-sm text-[var(--fg)] shadow-2xl animate-in"
          >
            <div className="flex shrink-0 items-center justify-between gap-3 border-b border-[var(--border)] px-4 py-3">
              <div className="min-w-0 [overflow-wrap:anywhere]">
                <span className="font-mono text-xs font-bold text-[var(--primary)]">
                  Ticket #{selectedTicket.ticketNumber}
                </span>
                <h3 id="ticket-modal-title" className="text-base font-bold text-[var(--fg)]">
                  {selectedTicket.subject}
                </h3>
              </div>
              <button
                ref={closeRef}
                type="button"
                onClick={() => setSelectedTicketId(null)}
                disabled={busyTicketId !== null}
                className="flex h-11 w-11 shrink-0 items-center justify-center rounded-full border border-[var(--border)] bg-[var(--bg)] text-[var(--muted)] hover:text-[var(--fg)]"
                aria-label="Close ticket details"
              >
                <UntitledIcon name="x" size={16} />
              </button>
            </div>

            <div className="min-h-0 flex-1 space-y-3 overflow-y-auto overscroll-contain px-4 py-3 [overflow-wrap:anywhere]">
              <div className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-3 text-xs space-y-1.5">
                <div className="flex flex-wrap justify-between gap-x-3 gap-y-1">
                  <span className="text-[var(--muted)]">Driver User ID:</span>
                  <span className="min-w-0 font-mono text-[var(--fg)]">{selectedTicket.userId}</span>
                </div>
                {selectedTicket.bookingId && (
                  <div className="flex flex-wrap justify-between gap-x-3 gap-y-1">
                    <span className="text-[var(--muted)]">Associated Booking:</span>
                    <span className="min-w-0 font-mono font-bold text-[var(--primary)]">
                      #{selectedTicket.bookingId}
                    </span>
                  </div>
                )}
                <div className="flex flex-wrap justify-between gap-x-3 gap-y-1">
                  <span className="text-[var(--muted)]">Submitted At:</span>
                  <span>{new Date(selectedTicket.createdAt).toLocaleString()}</span>
                </div>
                <div className="flex flex-wrap justify-between gap-x-3 gap-y-1">
                  <span className="text-[var(--muted)]">Current Status:</span>
                  <span className="font-bold uppercase text-[var(--primary)]">
                    {statusLabel(selectedTicket)}
                  </span>
                </div>
              </div>

              <div>
                <span className="text-xs font-semibold text-[var(--muted)] block mb-1">
                  Driver Inquiry Message:
                </span>
                <div className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-3 text-xs whitespace-pre-wrap leading-relaxed">
                  {ticketPresentation(selectedTicket).inquiry}
                </div>
              </div>

              {ticketPresentation(selectedTicket).note && <div className="operator-ticket-existing-response"><strong>Operator response</strong><p>{ticketPresentation(selectedTicket).note}</p></div>}

              <section className="space-y-2" aria-label="Ticket messages">
                <h4 className="font-semibold">Messages</h4>
                {messageError && <p role="alert">{messageError}</p>}
                {!messages && !messageError && <p role="status">Loading messages…</p>}
                {!messages && messageError && <button type="button" className="btn-outline"
                  onClick={() => setThreadVersion(value => value + 1)}>Retry messages</button>}
                {messages?.length === 0 && <p>No messages yet.</p>}
                {messages?.map(item => <p key={item.id} className="whitespace-pre-wrap break-words">
                  <strong>{formatStatus(item.senderRole)}</strong> · {item.message}
                </p>)}
                {messages && selectedTicket.serverStatus !== "CLOSED" && (
                  <form className="flex flex-wrap gap-2" onSubmit={sendReply}>
                    <input className="input min-w-0 flex-1" aria-label="Reply to driver" value={reply}
                      onChange={event => setReply(event.target.value)} disabled={busyTicketId !== null} required />
                    <button className="btn-outline" type="submit" disabled={!reply.trim() || loading || busyTicketId !== null}>Send reply</button>
                  </form>
                )}
              </section>

              {selectedTicket.status !== "resolved" && (
                <div className="operator-ticket-decision-form">
                  <fieldset><legend>Decision</legend><div className="operator-ticket-decision-options">
                    <label><input type="radio" name="ticket-decision" checked={decision === "approved"} onChange={() => setDecision("approved")} />Approve</label>
                    <label><input type="radio" name="ticket-decision" checked={decision === "rejected"} onChange={() => setDecision("rejected")} />Reject</label>
                  </div></fieldset>
                  <label htmlFor="operator-ticket-reason">Reason for {decision === "approved" ? "approval" : "rejection"}</label>
                  <textarea id="operator-ticket-reason" name="decisionReason" autoComplete="off" className="input" rows={2} maxLength={900} placeholder="Explain why this ticket is approved or rejected…" value={decisionReason} onChange={event => setDecisionReason(event.target.value)} />
                  <label htmlFor="operator-ticket-detail">{decision === "approved" ? "What was fixed" : "Outstanding issue"}</label>
                  <textarea id="operator-ticket-detail" name="decisionDetail" autoComplete="off" className="input" rows={2} maxLength={900} placeholder={decision === "approved" ? "Describe the completed fix…" : "Explain what remains unresolved or prevents approval…"} value={decisionDetail} onChange={event => setDecisionDetail(event.target.value)} />
                </div>
              )}
            </div>

            <div className="flex shrink-0 flex-wrap justify-end gap-2 border-t border-[var(--border)] px-4 py-3">
              <button
                type="button"
                className="btn-outline text-xs py-1.5 px-3"
                onClick={() => setSelectedTicketId(null)}
                disabled={busyTicketId !== null}
              >
                Close
              </button>

              {selectedTicket.status === "open" && (
                <button
                  type="button"
                  className="btn-outline text-xs py-1.5 px-3 text-amber-600 border-amber-500/30 hover:bg-amber-500/10"
                  disabled={loading || busyTicketId !== null}
                  onClick={() => void updateTicket(selectedTicket, "IN_PROGRESS")}
                >
                  Mark In Progress
                </button>
              )}

              {selectedTicket.status !== "resolved" && (
                <button
                  type="button"
                  className="btn-primary"
                  disabled={loading || busyTicketId !== null || !decisionReason.trim() || !decisionDetail.trim()}
                  onClick={() => void updateTicket(selectedTicket, "RESOLVED", formatTicketDecision(decision, decisionReason, decisionDetail), decision)}
                >
                  {busyTicketId === selectedTicket.id ? "Saving…" : decision === "approved" ? "Approve ticket" : "Reject ticket"}
                </button>
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
