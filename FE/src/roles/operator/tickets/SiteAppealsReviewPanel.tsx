import { useEffect, useState } from "react"
import { appealsApi, type FinancialAppeal } from "../../../lib/appealsApi"
import { supportTicketsApi, type GeneralSupportTicket, type SupportTicketStatus } from "../../../lib/supportTicketsApi"
import { showUiToast } from "../../../lib/uiToast"

export function SiteAppealsReviewPanel({
  siteId,
  isOwner = false,
  showSupport = true,
}: {
  siteId: string
  isOwner?: boolean
  showSupport?: boolean
}) {
  const [appeals, setAppeals] = useState<FinancialAppeal[]>([])
  const [supportTickets, setSupportTickets] = useState<GeneralSupportTicket[]>([])
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState("")
  const [supportError, setSupportError] = useState("")
  const [supportReplies, setSupportReplies] = useState<Record<string, string>>({})
  const [busyId, setBusyId] = useState<string | null>(null)
  const [decisionNote, setDecisionNote] = useState<Record<string, string>>({})
  const [approvedAmounts, setApprovedAmounts] = useState<Record<string, string>>({})

  async function refresh() {
    setLoading(true)
    setError("")
    setSupportError("")
    try {
      const [appealList, generalList] = await Promise.allSettled([
        siteId ? appealsApi.listSiteAppeals(siteId) : Promise.resolve([]),
        siteId && showSupport ? supportTicketsApi.listStaff({ siteId }) : Promise.resolve([]),
      ])
      if (appealList.status === "fulfilled") setAppeals(appealList.value)
      else setError(appealList.reason instanceof Error ? appealList.reason.message : "Could not load site appeals.")
      if (generalList.status === "fulfilled") setSupportTickets(generalList.value)
      else setSupportError(generalList.reason instanceof Error ? generalList.reason.message : "Could not load general support tickets.")
    } catch (err) {
      setError(err instanceof Error ? err.message : "Could not load site appeals.")
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void refresh()
  }, [siteId, showSupport])

  async function handleStartReview(appealId: string) {
    if (!siteId || busyId) return
    setBusyId(appealId)
    try {
      await appealsApi.startReview(siteId, appealId)
      showUiToast("Appeal moved to In Review", "You can now decide or escalate this appeal.")
      await refresh()
    } catch (err) {
      showUiToast("Action failed", err instanceof Error ? err.message : "Could not start review.", "error")
    } finally {
      setBusyId(null)
    }
  }

  async function handleEscalate(appealId: string) {
    if (!siteId || busyId) return
    setBusyId(appealId)
    try {
      await appealsApi.escalate(siteId, appealId, decisionNote[appealId])
      showUiToast("Escalated to Owner", "This appeal is now flagged for Owner review.")
      await refresh()
    } catch (err) {
      showUiToast("Escalation failed", err instanceof Error ? err.message : "Could not escalate.", "error")
    } finally {
      setBusyId(null)
    }
  }

  async function handleDecide(appeal: FinancialAppeal, decision: "ACCEPTED" | "REJECTED") {
    if (!siteId || busyId) return
    const note = (decisionNote[appeal.appealId] || "").trim()
    if (!note) {
      setError("Please enter a decision note before approving or rejecting.")
      return
    }
    const amtRaw = approvedAmounts[appeal.appealId]?.trim()
    const amt = amtRaw ? Number(amtRaw) : appeal.requestedAdjustmentAmount ?? undefined
    setBusyId(appeal.appealId)
    setError("")
    try {
      await appealsApi.decide(siteId, appeal.appealId, {
        decision,
        approvedAdjustmentAmount: decision === "ACCEPTED" ? amt : undefined,
        decisionNote: note,
      })
      showUiToast(`Appeal ${decision}`, `${appeal.appealNumber} decided.`)
      await refresh()
    } catch (err) {
      const msg = err instanceof Error ? err.message : "Could not record decision."
      setError(msg)
      showUiToast("Decision failed", msg, "error")
    } finally {
      setBusyId(null)
    }
  }

  async function handleRefundTransition(refundId: string, nextStatus: string) {
    if (busyId) return
    setBusyId(refundId)
    try {
      await appealsApi.transitionRefund(refundId, nextStatus, isOwner)
      showUiToast("Refund updated", `Refund transitioned to ${nextStatus}.`)
      await refresh()
    } catch (err) {
      showUiToast("Refund transition failed", err instanceof Error ? err.message : "Failed to update refund.", "error")
    } finally {
      setBusyId(null)
    }
  }

  async function handleSupportStatus(ticketId: string, nextStatus: SupportTicketStatus) {
    if (busyId) return
    setBusyId(ticketId)
    try {
      await supportTicketsApi.updateStatus(ticketId, nextStatus)
      showUiToast("Support case updated", `Case transitioned to ${nextStatus}.`)
      await refresh()
    } catch (err) {
      showUiToast("Support update failed", err instanceof Error ? err.message : "Failed to update support ticket.", "error")
    } finally {
      setBusyId(null)
    }
  }

  async function replyToSupport(ticketId: string) {
    const message = supportReplies[ticketId]?.trim()
    if (!message || busyId) return
    setBusyId(ticketId)
    setSupportError("")
    try {
      await supportTicketsApi.addStaffMessage(ticketId, message)
      setSupportReplies((current) => ({ ...current, [ticketId]: "" }))
      showUiToast("Reply sent", "The driver can read your reply in their ticket.")
    } catch (failure) {
      setSupportError(failure instanceof Error ? failure.message : "Could not send the reply.")
    } finally {
      setBusyId(null)
    }
  }

  return (
    <div className="space-y-6 text-sm">
      {error && (
        <div role="alert" className="rounded-xl border border-[var(--border)] bg-[#FDE68A] p-3.5 text-sm text-[#78350F]">
          {error}
        </div>
      )}

      <section className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-5 space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div>
            <h3 className="text-base font-bold text-[var(--fg)]">Financial Appeals Queue</h3>
            <p className="text-sm text-[var(--muted)]">Operations review lifecycle and linked Payment refund state.</p>
          </div>
          <button
            type="button"
            className="rounded-lg border border-[#343434]/40 px-3 py-1.5 text-sm font-semibold text-[#343434]"
            onClick={() => void refresh()}
            disabled={loading}
          >
            Refresh appeals
          </button>
        </div>

        {!siteId && (
          <p className="text-sm text-[var(--muted)]">Select a parking site to review its financial appeals.</p>
        )}

        {siteId && appeals.length === 0 && !loading && (
          <p className="text-sm text-[var(--muted)]">No financial appeals found for this site.</p>
        )}

        <div className="space-y-3">
          {appeals.map((a) => (
            <article key={a.appealId} className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 space-y-3 text-sm">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="flex flex-wrap items-center gap-2">
                  <strong className="font-mono">{a.appealNumber}</strong>
                  <span className="inline-flex items-center rounded-full border-0 bg-[#343434] px-3 py-1 text-sm font-semibold text-white">
                    {a.status}
                  </span>
                  {a.escalatedToOwner && (
                    <span className="inline-flex items-center rounded-full border-0 bg-[#FDE68A] px-3 py-1 text-sm font-semibold text-[#78350F]">
                      Escalated to Owner
                    </span>
                  )}
                  {a.refundStatus && (
                    <span className="inline-flex items-center rounded-full border-0 bg-[#B4E33F] px-3 py-1 text-sm font-semibold text-[#1A2E05]">
                      Refund: {a.refundStatus}
                    </span>
                  )}
                </div>
                <span className="text-sm text-[var(--muted)]">{new Date(a.createdAt).toLocaleString()}</span>
              </div>

              <p className="text-sm text-[var(--fg)]">{a.reason}</p>
              <div className="text-sm text-[var(--muted)]">
                Target: {a.targetType} · Requested: {a.requestedAdjustmentAmount?.toLocaleString() ?? 0} VND
                {a.resolutionMode ? ` · Resolution: ${a.resolutionMode}` : ""}
              </div>

              {(a.status === "SUBMITTED" || a.status === "IN_REVIEW") && (
                <div className="space-y-2 border-t border-[var(--border)] pt-3">
                  <div className="grid gap-2 sm:grid-cols-2">
                    <input
                      type="number"
                      className="input text-sm"
                      placeholder={`Approved amount (default ${a.requestedAdjustmentAmount ?? 0})`}
                      value={approvedAmounts[a.appealId] ?? ""}
                      onChange={(e) => setApprovedAmounts((p) => ({ ...p, [a.appealId]: e.target.value }))}
                    />
                    <input
                      type="text"
                      className="input text-sm"
                      placeholder="Decision note (required)"
                      value={decisionNote[a.appealId] ?? ""}
                      onChange={(e) => setDecisionNote((p) => ({ ...p, [a.appealId]: e.target.value }))}
                    />
                  </div>
                  <div className="flex flex-wrap gap-2">
                    {a.status === "SUBMITTED" && (
                      <button
                        type="button"
                        className="rounded-lg border border-[#343434]/40 px-3 py-1.5 text-sm font-semibold text-[#343434]"
                        disabled={busyId !== null}
                        onClick={() => void handleStartReview(a.appealId)}
                      >
                        Start Review
                      </button>
                    )}
                    {!isOwner && !a.escalatedToOwner && (
                      <button
                        type="button"
                        className="rounded-lg border border-[#343434]/40 px-3 py-1.5 text-sm font-semibold text-[#343434]"
                        disabled={busyId !== null}
                        onClick={() => void handleEscalate(a.appealId)}
                      >
                        Escalate to Owner
                      </button>
                    )}
                    <button
                      type="button"
                      className="btn-primary text-sm"
                      disabled={busyId !== null}
                      onClick={() => void handleDecide(a, "ACCEPTED")}
                    >
                      Accept Appeal
                    </button>
                    <button
                      type="button"
                      className="rounded-lg border border-[#343434]/40 px-3 py-1.5 text-sm font-semibold text-[#343434]"
                      disabled={busyId !== null}
                      onClick={() => void handleDecide(a, "REJECTED")}
                    >
                      Reject Appeal
                    </button>
                  </div>
                </div>
              )}

              {a.refundRequestId && a.refundStatus && a.refundStatus !== "REFUND_COMPLETED" && a.refundStatus !== "REJECTED" && (
                <div className="flex flex-wrap gap-2 border-t border-[var(--border)] pt-2">
                  {a.refundStatus === "REFUND_REQUESTED" && (
                    <button
                      type="button"
                      className="btn-primary text-sm"
                      disabled={busyId !== null}
                      onClick={() => void handleRefundTransition(a.refundRequestId!, "REFUND_APPROVED")}
                    >
                      Approve Refund Payout
                    </button>
                  )}
                  {a.refundStatus === "REFUND_APPROVED" && (
                    <button
                      type="button"
                      className="btn-primary text-sm"
                      disabled={busyId !== null}
                      onClick={() => void handleRefundTransition(a.refundRequestId!, "REFUND_SUBMITTED")}
                    >
                      Submit Refund
                    </button>
                  )}
                  {a.refundStatus === "REFUND_SUBMITTED" && (
                    <button
                      type="button"
                      className="btn-primary text-sm"
                      disabled={busyId !== null}
                      onClick={() => void handleRefundTransition(a.refundRequestId!, "REFUND_COMPLETED")}
                    >
                      Mark Refund Completed
                    </button>
                  )}
                </div>
              )}
            </article>
          ))}
        </div>
      </section>

      {showSupport && <section className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-5 space-y-4">
        <h3 className="text-base font-bold text-[var(--fg)]">General Support Cases</h3>
        {supportError && <p role="alert">{supportError}</p>}
        {loading && <p role="status">Loading support tickets…</p>}
        {!loading && !supportError && supportTickets.length === 0 && (
          <p className="text-sm text-[var(--muted)]">No asynchronous general support cases queued.</p>
        )}
        {supportTickets.length > 0 && (
          <div className="space-y-2.5">
            {supportTickets.map((t) => (
              <div key={t.ticketId} className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 flex flex-wrap items-center justify-between gap-3">
                <div className="space-y-1">
                  <div className="flex items-center gap-2">
                    <strong className="font-mono">{t.ticketNumber}</strong>
                    <span className="inline-flex items-center rounded-full border-0 bg-[#FDE68A] px-3 py-0.5 text-sm font-semibold text-[#78350F]">
                      {t.status}
                    </span>
                  </div>
                  <p className="font-semibold text-[var(--fg)]">{t.subject}</p>
                  <p className="text-sm text-[var(--muted)]">{t.description}</p>
                </div>
                <div className="flex flex-wrap gap-2">
                  {t.status === "OPEN" && (
                    <button
                      type="button"
                      className="rounded-lg border border-[#343434]/40 px-3 py-1.5 text-sm font-semibold text-[#343434]"
                      disabled={busyId !== null}
                      onClick={() => void handleSupportStatus(t.ticketId, "IN_PROGRESS")}
                    >
                      Start Progress
                    </button>
                  )}
                  {t.status !== "RESOLVED" && t.status !== "CLOSED" && (
                    <button
                      type="button"
                      className="btn-primary text-sm"
                      disabled={busyId !== null}
                      onClick={() => void handleSupportStatus(t.ticketId, "RESOLVED")}
                    >
                      Resolve
                    </button>
                  )}
                </div>
                {t.status !== "CLOSED" && <form className="flex w-full flex-wrap gap-2" onSubmit={event => { event.preventDefault(); void replyToSupport(t.ticketId) }}>
                  <input aria-label={`Reply to ${t.ticketNumber}`} className="input min-w-0 flex-1" value={supportReplies[t.ticketId] ?? ""}
                    onChange={event => setSupportReplies((current) => ({ ...current, [t.ticketId]: event.target.value }))} disabled={busyId !== null} />
                  <button type="submit" className="btn-outline" disabled={busyId !== null || !supportReplies[t.ticketId]?.trim()}>Send reply</button>
                </form>}
              </div>
            ))}
          </div>
        )}
      </section>}
    </div>
  )
}
