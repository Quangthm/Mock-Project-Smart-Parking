import { useEffect, useState, type FormEvent } from "react"
import { useApp } from "../../../context/AppContext"
import { getSessionGeneration } from "../../../lib/authApi"
import {
  appealsApi,
  type EligibleAppealTarget,
  type FinancialAppeal,
  type PaymentRefundRecord,
} from "../../../lib/appealsApi"
import {
  supportTicketsApi,
  type GeneralSupportTicket,
  type SupportTicketCategory,
} from "../../../lib/supportTicketsApi"
import { PageHeader } from "../../../components/ui/PageHeader"
import { showUiToast } from "../../../lib/uiToast"

type SupportTab = "appeals" | "general"

const APPEAL_BADGE_STYLE: Record<string, string> = {
  SUBMITTED: "bg-[#FDE68A] text-[#78350F]",
  IN_REVIEW: "bg-[#343434] text-white",
  ACCEPTED: "bg-[#B4E33F] text-[#1A2E05]",
  REJECTED: "bg-[#E5E7EB] text-[#1F2937]",
}

const REFUND_BADGE_STYLE: Record<string, string> = {
  REFUND_REQUESTED: "bg-[#FDE68A] text-[#78350F]",
  REFUND_APPROVED: "bg-[#B4E33F] text-[#1A2E05]",
  REFUND_SUBMITTED: "bg-[#343434] text-white",
  REFUND_COMPLETED: "bg-[#B4E33F] text-[#1A2E05]",
  REJECTED: "bg-[#E5E7EB] text-[#1F2937]",
  NOT_APPLICABLE: "bg-[#F3F4F6] text-[#374151]",
}

const TICKET_BADGE_STYLE: Record<string, string> = {
  OPEN: "bg-[#FDE68A] text-[#78350F]",
  IN_PROGRESS: "bg-[#343434] text-white",
  WAITING_FOR_CUSTOMER: "bg-[#FDE68A] text-[#78350F]",
  RESOLVED: "bg-[#B4E33F] text-[#1A2E05]",
  CLOSED: "bg-[#E5E7EB] text-[#1F2937]",
}

const GENERAL_CATEGORIES: { value: SupportTicketCategory; label: string }[] = [
  { value: "GENERAL_INQUIRY", label: "General inquiry" },
  { value: "FACILITY_COMPLAINT", label: "Facility or slot issue" },
  { value: "SYSTEM_BUG", label: "App / QR / scanner issue" },
  { value: "ACCOUNT_RECOVERY", label: "Account / vehicle assistance" },
  { value: "PAYMENT_DISPUTE", label: "Other billing question (non-appeal)" },
]

function targetKey(target: EligibleAppealTarget) {
  return `${target.targetType}:${target.targetId}`
}

export function DriverSupport() {
  const { user } = useApp()
  const scope = user?.role === "driver" ? `${user.id}:${getSessionGeneration()}` : ""

  const [tab, setTab] = useState<SupportTab>("appeals")

  // Financial Appeals state
  const [targets, setTargets] = useState<EligibleAppealTarget[]>([])
  const [appeals, setAppeals] = useState<FinancialAppeal[]>([])
  const [refundsById, setRefundsById] = useState<Record<string, PaymentRefundRecord>>({})
  const [selectedTargetKey, setSelectedTargetKey] = useState("")
  const [appealReason, setAppealReason] = useState("")
  const [appealEvidenceUrl, setAppealEvidenceUrl] = useState("")
  const [requestedAmount, setRequestedAmount] = useState("")
  const [appealIdempotencyKey, setAppealIdempotencyKey] = useState(() => crypto.randomUUID())
  const [appealsLoading, setAppealsLoading] = useState(false)
  const [appealsError, setAppealsError] = useState("")
  const [submittingAppeal, setSubmittingAppeal] = useState(false)

  // General Support state
  const [tickets, setTickets] = useState<GeneralSupportTicket[]>([])
  const [selectedTicket, setSelectedTicket] = useState<GeneralSupportTicket | null>(null)
  const [ticketCategory, setTicketCategory] = useState<SupportTicketCategory>("GENERAL_INQUIRY")
  const [ticketSubject, setTicketSubject] = useState("")
  const [ticketDescription, setTicketDescription] = useState("")
  const [ticketPriority, setTicketPriority] = useState<"LOW" | "MEDIUM" | "HIGH">("MEDIUM")
  const [ticketIdempotencyKey, setTicketIdempotencyKey] = useState(() => crypto.randomUUID())
  const [replyMessage, setReplyMessage] = useState("")
  const [ticketsLoading, setTicketsLoading] = useState(false)
  const [ticketsError, setTicketsError] = useState("")
  const [submittingTicket, setSubmittingTicket] = useState(false)

  async function loadAppeals() {
    if (!scope) return
    setAppealsLoading(true)
    setAppealsError("")
    try {
      const [eligible, mine, refunds] = await Promise.all([
        appealsApi.listEligibleTargets(),
        appealsApi.listMine(),
        appealsApi.listMyRefunds().catch(() => [] as PaymentRefundRecord[]),
      ])
      setTargets(eligible)
      setAppeals(mine)
      setRefundsById(Object.fromEntries(refunds.map((r) => [r.refundRequestId, r])))
      const firstOpen = eligible.find((t) => !t.existingAppealId)
      if (!selectedTargetKey && firstOpen) {
        setSelectedTargetKey(targetKey(firstOpen))
        setRequestedAmount(String(firstOpen.eligibleAmount))
      }
    } catch (err) {
      setAppealsError(err instanceof Error ? err.message : "Could not load financial appeals.")
    } finally {
      setAppealsLoading(false)
    }
  }

  async function loadTickets() {
    if (!scope) return
    setTicketsLoading(true)
    setTicketsError("")
    try {
      const list = await supportTicketsApi.listMine()
      setTickets(list)
    } catch (err) {
      setTicketsError(err instanceof Error ? err.message : "Could not load support tickets.")
    } finally {
      setTicketsLoading(false)
    }
  }

  useEffect(() => {
    if (!scope) return
    void loadAppeals()
    void loadTickets()
  }, [scope])

  if (!user || user.role !== "driver") {
    return (
      <div className="p-6 text-sm text-[var(--muted)]" role="status">
        Sign in as a Driver to access financial appeals and support.
      </div>
    )
  }

  const chosenTarget = targets.find((t) => targetKey(t) === selectedTargetKey) ?? null

  async function handleSubmitAppeal(event: FormEvent) {
    event.preventDefault()
    if (!chosenTarget || submittingAppeal) return
    if (appealReason.trim().length < 5) {
      setAppealsError("Please explain your financial appeal clearly (at least 5 characters).")
      return
    }

    const parsedAmount = requestedAmount.trim() ? Number(requestedAmount) : null
    if (parsedAmount !== null && (!Number.isFinite(parsedAmount) || parsedAmount <= 0)) {
      setAppealsError("Requested adjustment amount must be greater than zero.")
      return
    }

    setSubmittingAppeal(true)
    setAppealsError("")
    try {
      const created = await appealsApi.submit(
        {
          targetType: chosenTarget.targetType,
          targetId: chosenTarget.targetId,
          sessionFineId: chosenTarget.sessionFineId,
          reason: appealReason.trim(),
          evidenceUrl: appealEvidenceUrl.trim() || null,
          requestedAdjustmentAmount: parsedAmount,
        },
        appealIdempotencyKey,
      )
      showUiToast(
        created.isReplayed ? "Appeal already recorded" : "Appeal submitted",
        `Appeal ${created.appealNumber} is now ${created.status}.`,
      )
      setAppealReason("")
      setAppealEvidenceUrl("")
      setAppealIdempotencyKey(crypto.randomUUID())
      await loadAppeals()
    } catch (err) {
      const msg = err instanceof Error ? err.message : "Could not submit financial appeal."
      setAppealsError(msg)
      showUiToast("Appeal submission failed", msg, "error")
    } finally {
      setSubmittingAppeal(false)
    }
  }

  async function handleCreateSupportTicket(event: FormEvent) {
    event.preventDefault()
    if (submittingTicket) return
    if (ticketSubject.trim().length < 3 || ticketDescription.trim().length < 5) {
      setTicketsError("Subject (min 3 chars) and description (min 5 chars) are required.")
      return
    }

    setSubmittingTicket(true)
    setTicketsError("")
    try {
      const created = await supportTicketsApi.create(
        {
          category: ticketCategory,
          subject: ticketSubject.trim(),
          description: ticketDescription.trim(),
          priority: ticketPriority,
        },
        ticketIdempotencyKey,
      )
      showUiToast("Support ticket created", `Ticket ${created.ticketNumber} is open.`)
      setTicketSubject("")
      setTicketDescription("")
      setTicketIdempotencyKey(crypto.randomUUID())
      await loadTickets()
    } catch (err) {
      const msg = err instanceof Error ? err.message : "Could not submit support ticket."
      setTicketsError(msg)
      showUiToast("Ticket creation failed", msg, "error")
    } finally {
      setSubmittingTicket(false)
    }
  }

  async function openTicketThread(ticket: GeneralSupportTicket) {
    try {
      const full = await supportTicketsApi.getMine(ticket.ticketId)
      setSelectedTicket(full)
    } catch (err) {
      setTicketsError(err instanceof Error ? err.message : "Could not load ticket conversation.")
    }
  }

  async function handleSendReply(event: FormEvent) {
    event.preventDefault()
    if (!selectedTicket || !replyMessage.trim()) return
    try {
      const updated = await supportTicketsApi.addDriverMessage(selectedTicket.ticketId, replyMessage.trim())
      setSelectedTicket(updated)
      setReplyMessage("")
      await loadTickets()
    } catch (err) {
      setTicketsError(err instanceof Error ? err.message : "Could not post reply.")
    }
  }

  function resolveRefundDisplay(appeal: FinancialAppeal): { label: string; style: string } {
    if (!appeal.refundRequestId) {
      if (appeal.resolutionMode === "PRE_CUTOFF_WAIVER") {
        return { label: "Waived before checkout (No refund needed)", style: REFUND_BADGE_STYLE.NOT_APPLICABLE }
      }
      if (appeal.resolutionMode === "POST_CUTOFF_ADJUSTMENT") {
        return { label: "Pending settlement / Next preparation credit", style: REFUND_BADGE_STYLE.REFUND_REQUESTED }
      }
      return { label: "Not applicable", style: REFUND_BADGE_STYLE.NOT_APPLICABLE }
    }
    const live = refundsById[appeal.refundRequestId]
    const status = live?.status ?? appeal.refundStatus ?? "REFUND_REQUESTED"
    return {
      label: status,
      style: REFUND_BADGE_STYLE[status] ?? REFUND_BADGE_STYLE.REFUND_REQUESTED,
    }
  }

  return (
    <div className="driver-support-page space-y-6 text-sm">
      <PageHeader
        title="Appeals & Customer Support"
        description="Submit financial appeals on verified charges or issued fines, and track Operations review separately from Payment refunds."
      />

      <div className="flex flex-wrap gap-2">
        <button
          type="button"
          onClick={() => setTab("appeals")}
          className={`rounded-full px-4 py-2 text-sm font-semibold transition-colors ${
            tab === "appeals"
              ? "bg-[#343434] text-white"
              : "border border-[#343434]/30 bg-[var(--card)] text-[var(--fg)]"
          }`}
        >
          Financial Appeals ({appeals.length})
        </button>
        <button
          type="button"
          onClick={() => setTab("general")}
          className={`rounded-full px-4 py-2 text-sm font-semibold transition-colors ${
            tab === "general"
              ? "bg-[#343434] text-white"
              : "border border-[#343434]/30 bg-[var(--card)] text-[var(--fg)]"
          }`}
        >
          General Support ({tickets.length})
        </button>
      </div>

      {tab === "appeals" && (
        <div className="grid gap-6 lg:grid-cols-2">
          <form onSubmit={handleSubmitAppeal} className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-5 space-y-4">
            <h2 className="text-base font-bold text-[var(--fg)]">Submit a Financial Appeal</h2>
            <p className="text-sm text-[var(--muted)]">
              Only your settled parking charges, paid checkout fines, or officially issued unpaid session fines are eligible.
              Facility-failure cancellations are already explained in your Booking History without submitting an appeal.
            </p>

            {appealsError && (
              <div role="alert" className="rounded-lg border border-[var(--border)] bg-[#FDE68A] p-3 text-sm text-[#78350F]">
                {appealsError}
              </div>
            )}

            <div>
              <label className="block text-sm font-semibold mb-1.5" htmlFor="appeal-target">
                Eligible charge or issued fine
              </label>
              <select
                id="appeal-target"
                className="input w-full text-sm"
                value={selectedTargetKey}
                onChange={(e) => {
                  const nextKey = e.target.value
                  setSelectedTargetKey(nextKey)
                  const match = targets.find((t) => targetKey(t) === nextKey)
                  if (match) setRequestedAmount(String(match.eligibleAmount))
                  setAppealIdempotencyKey(crypto.randomUUID())
                }}
              >
                <option value="">-- Select an eligible item --</option>
                {targets.map((t) => (
                  <option key={targetKey(t)} value={targetKey(t)} disabled={Boolean(t.existingAppealId)}>
                    [{t.targetType}] {t.label} — {t.eligibleAmount.toLocaleString()} {t.currency}
                    {t.existingAppealId ? ` (Already appealed: ${t.existingAppealStatus})` : ""}
                  </option>
                ))}
              </select>
              {targets.length === 0 && !appealsLoading && (
                <p className="mt-1.5 text-sm text-[var(--muted)]">
                  No eligible settled parking charges or issued fines were found for your account.
                </p>
              )}
            </div>

            <div>
              <label className="block text-sm font-semibold mb-1.5" htmlFor="appeal-amount">
                Requested adjustment amount (VND)
              </label>
              <input
                id="appeal-amount"
                type="number"
                min={1}
                step={1000}
                className="input w-full text-sm"
                value={requestedAmount}
                onChange={(e) => {
                  setRequestedAmount(e.target.value)
                  setAppealIdempotencyKey(crypto.randomUUID())
                }}
                placeholder="e.g. 20000"
              />
            </div>

            <div>
              <label className="block text-sm font-semibold mb-1.5" htmlFor="appeal-evidence">
                Evidence URL (optional)
              </label>
              <input
                id="appeal-evidence"
                type="url"
                className="input w-full text-sm"
                value={appealEvidenceUrl}
                onChange={(e) => {
                  setAppealEvidenceUrl(e.target.value)
                  setAppealIdempotencyKey(crypto.randomUUID())
                }}
                placeholder="https://..."
              />
            </div>

            <div>
              <label className="block text-sm font-semibold mb-1.5" htmlFor="appeal-reason">
                Reason & details
              </label>
              <textarea
                id="appeal-reason"
                className="input w-full text-sm"
                rows={4}
                value={appealReason}
                onChange={(e) => {
                  setAppealReason(e.target.value)
                  setAppealIdempotencyKey(crypto.randomUUID())
                }}
                placeholder="Describe the billing or fine discrepancy..."
                required
              />
            </div>

            <div className="flex items-center justify-end gap-2">
              <button
                type="button"
                className="rounded-lg border border-[#343434]/40 px-4 py-2 text-sm font-semibold text-[#343434]"
                onClick={() => void loadAppeals()}
                disabled={appealsLoading}
              >
                Refresh
              </button>
              <button
                type="submit"
                className="btn-primary text-sm"
                disabled={submittingAppeal || !chosenTarget || Boolean(chosenTarget?.existingAppealId)}
              >
                {submittingAppeal ? "Submitting…" : "Submit Financial Appeal"}
              </button>
            </div>
          </form>

          <div className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-5 space-y-4">
            <h2 className="text-base font-bold text-[var(--fg)]">Your Appeals History</h2>
            {appealsLoading && <p className="text-sm text-[var(--muted)]" role="status">Loading appeals…</p>}
            {!appealsLoading && appeals.length === 0 && (
              <p className="text-sm text-[var(--muted)]">You have not submitted any financial appeals yet.</p>
            )}
            <div className="space-y-3">
              {appeals.map((appeal) => {
                const refund = resolveRefundDisplay(appeal)
                return (
                  <article key={appeal.appealId} className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 space-y-2.5 text-sm">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <strong className="font-mono text-sm text-[var(--fg)]">{appeal.appealNumber}</strong>
                      <span className="text-sm text-[var(--muted)]">{new Date(appeal.createdAt).toLocaleString()}</span>
                    </div>

                    <div className="flex flex-wrap gap-2">
                      <span className={`inline-flex items-center rounded-full border-0 px-3 py-1 text-sm font-semibold ${APPEAL_BADGE_STYLE[appeal.status] ?? "bg-[#F3F4F6] text-[#1F2937]"}`}>
                        Operations Review: {appeal.status}
                      </span>
                      <span className={`inline-flex items-center rounded-full border-0 px-3 py-1 text-sm font-semibold ${refund.style}`}>
                        Payment Refund: {refund.label}
                      </span>
                    </div>

                    <p className="text-sm text-[var(--fg)]">{appeal.reason}</p>
                    <div className="grid gap-1 text-sm text-[var(--muted)]">
                      <span>Target: {appeal.targetType} ({appeal.requestedAdjustmentAmount?.toLocaleString() ?? 0} VND requested)</span>
                      {appeal.approvedAdjustmentAmount != null && (
                        <span>Approved adjustment: {appeal.approvedAdjustmentAmount.toLocaleString()} VND ({appeal.resolutionMode})</span>
                      )}
                      {appeal.decisionNote && <span>Reviewer note: {appeal.decisionNote}</span>}
                    </div>
                  </article>
                )
              })}
            </div>
          </div>
        </div>
      )}

      {tab === "general" && (
        <div className="grid gap-6 lg:grid-cols-2">
          <form onSubmit={handleCreateSupportTicket} className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-5 space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 className="text-base font-bold text-[var(--fg)]">General Support Inquiry</h2>
              <span className="inline-flex items-center rounded-full border-0 bg-[#F3F4F6] px-3 py-1 text-sm font-semibold text-[#374151]">
                Async · No refund authority
              </span>
            </div>

            {ticketsError && (
              <div role="alert" className="rounded-lg border border-[var(--border)] bg-[#FDE68A] p-3 text-sm text-[#78350F]">
                {ticketsError}
              </div>
            )}

            <div>
              <label className="block text-sm font-semibold mb-1.5" htmlFor="ticket-category">Category</label>
              <select
                id="ticket-category"
                className="input w-full text-sm"
                value={ticketCategory}
                onChange={(e) => {
                  setTicketCategory(e.target.value as SupportTicketCategory)
                  setTicketIdempotencyKey(crypto.randomUUID())
                }}
              >
                {GENERAL_CATEGORIES.map((c) => (
                  <option key={c.value} value={c.value}>{c.label}</option>
                ))}
              </select>
            </div>

            <div>
              <label className="block text-sm font-semibold mb-1.5" htmlFor="ticket-priority">Priority</label>
              <select
                id="ticket-priority"
                className="input w-full text-sm"
                value={ticketPriority}
                onChange={(e) => {
                  setTicketPriority(e.target.value as "LOW" | "MEDIUM" | "HIGH")
                  setTicketIdempotencyKey(crypto.randomUUID())
                }}
              >
                <option value="LOW">Low</option>
                <option value="MEDIUM">Medium</option>
                <option value="HIGH">High</option>
              </select>
            </div>

            <div>
              <label className="block text-sm font-semibold mb-1.5" htmlFor="ticket-subject">Subject</label>
              <input
                id="ticket-subject"
                type="text"
                className="input w-full text-sm"
                value={ticketSubject}
                onChange={(e) => {
                  setTicketSubject(e.target.value)
                  setTicketIdempotencyKey(crypto.randomUUID())
                }}
                placeholder="Brief summary of your question"
                required
              />
            </div>

            <div>
              <label className="block text-sm font-semibold mb-1.5" htmlFor="ticket-description">Message</label>
              <textarea
                id="ticket-description"
                className="input w-full text-sm"
                rows={4}
                value={ticketDescription}
                onChange={(e) => {
                  setTicketDescription(e.target.value)
                  setTicketIdempotencyKey(crypto.randomUUID())
                }}
                placeholder="Describe how our support team can help..."
                required
              />
            </div>

            <div className="flex justify-end gap-2">
              <button
                type="button"
                className="rounded-lg border border-[#343434]/40 px-4 py-2 text-sm font-semibold text-[#343434]"
                onClick={() => void loadTickets()}
                disabled={ticketsLoading}
              >
                Refresh
              </button>
              <button type="submit" className="btn-primary text-sm" disabled={submittingTicket}>
                {submittingTicket ? "Sending…" : "Send Support Request"}
              </button>
            </div>
          </form>

          <div className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-5 space-y-4">
            <h2 className="text-base font-bold text-[var(--fg)]">Your General Support Cases</h2>
            {ticketsLoading && <p className="text-sm text-[var(--muted)]" role="status">Loading support cases…</p>}
            {!ticketsLoading && tickets.length === 0 && (
              <p className="text-sm text-[var(--muted)]">No general support cases found.</p>
            )}
            <div className="space-y-3">
              {tickets.map((t) => (
                <article key={t.ticketId} className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 space-y-2 text-sm">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <strong className="font-mono text-sm text-[var(--fg)]">{t.ticketNumber}</strong>
                    <span className={`inline-flex items-center rounded-full border-0 px-3 py-1 text-sm font-semibold ${TICKET_BADGE_STYLE[t.status] ?? "bg-[#F3F4F6] text-[#1F2937]"}`}>
                      {t.status}
                    </span>
                  </div>
                  <p className="font-semibold text-[var(--fg)]">{t.subject}</p>
                  <p className="text-sm text-[var(--muted)]">{t.description}</p>
                  <div className="flex items-center justify-between pt-1">
                    <span className="text-sm text-[var(--muted)]">{new Date(t.createdAt).toLocaleString()}</span>
                    <button
                      type="button"
                      className="rounded-lg border border-[#343434]/40 px-3 py-1.5 text-sm font-semibold text-[#343434]"
                      onClick={() => void openTicketThread(t)}
                    >
                      View messages
                    </button>
                  </div>
                </article>
              ))}
            </div>

            {selectedTicket && (
              <div className="mt-4 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 space-y-3 text-sm">
                <div className="flex items-center justify-between">
                  <strong>{selectedTicket.ticketNumber} · {selectedTicket.subject}</strong>
                  <button
                    type="button"
                    className="rounded-lg border border-[#343434]/40 px-3 py-1 text-sm text-[#343434]"
                    onClick={() => setSelectedTicket(null)}
                  >
                    Close thread
                  </button>
                </div>
                <div className="space-y-2 max-h-56 overflow-y-auto">
                  {(selectedTicket.messages ?? []).map((m) => (
                    <div key={m.id} className="rounded-lg bg-[var(--card)] p-2.5 text-sm">
                      <div className="flex justify-between text-[var(--muted)]">
                        <strong>{m.senderRole}</strong>
                        <span>{new Date(m.createdAt).toLocaleString()}</span>
                      </div>
                      <p className="mt-1 text-[var(--fg)]">{m.message}</p>
                    </div>
                  ))}
                </div>
                {selectedTicket.status !== "CLOSED" && (
                  <form onSubmit={handleSendReply} className="flex gap-2">
                    <input
                      type="text"
                      className="input flex-1 text-sm"
                      placeholder="Write a follow-up message..."
                      value={replyMessage}
                      onChange={(e) => setReplyMessage(e.target.value)}
                    />
                    <button type="submit" className="btn-primary text-sm">Send</button>
                  </form>
                )}
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  )
}
