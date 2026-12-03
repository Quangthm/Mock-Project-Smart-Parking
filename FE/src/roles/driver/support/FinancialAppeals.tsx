import { useEffect, useState, type FormEvent } from "react"
import { getSessionGeneration } from "../../../lib/authApi"
import {
  appealsApi,
  type EligibleAppealTarget,
  type FinancialAppeal,
  type PaymentRefundRecord,
} from "../../../lib/appealsApi"
import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import { GroupedNumberInput } from "../../../components/forms/GroupedNumberInput"
import { showUiToast } from "../../../lib/uiToast"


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

function targetKey(target: EligibleAppealTarget) {
  return `${target.targetType}:${target.targetId}`
}

export function FinancialAppeals({ generation }: { generation: number }) {
  const isCurrentSession = () => generation === getSessionGeneration()

  // Financial Appeals state
  const [targets, setTargets] = useState<EligibleAppealTarget[]>([])
  const [appeals, setAppeals] = useState<FinancialAppeal[]>([])
  const [refundsById, setRefundsById] = useState<Record<string, PaymentRefundRecord>>({})
  const [refundState, setRefundState] = useState<"loading" | "ready" | "error">("loading")
  const [selectedTargetKey, setSelectedTargetKey] = useState("")
  const [appealReason, setAppealReason] = useState("")
  const [appealEvidenceUrl, setAppealEvidenceUrl] = useState("")
  const [requestedAmount, setRequestedAmount] = useState("")
  const [appealIdempotencyKey, setAppealIdempotencyKey] = useState(() => crypto.randomUUID())
  const [appealsLoading, setAppealsLoading] = useState(false)
  const [appealsError, setAppealsError] = useState("")
  const [submittingAppeal, setSubmittingAppeal] = useState(false)

  async function loadAppeals() {
    if (!isCurrentSession()) return
    setAppealsLoading(true)
    setAppealsError("")
    try {
      const [eligible, mine] = await Promise.all([
        appealsApi.listEligibleTargets(),
        appealsApi.listMine(),
      ])
      if (!isCurrentSession()) return
      setTargets(eligible)
      setAppeals(mine)
      const firstOpen = eligible.find((t) => !t.existingAppealId)
      if (!selectedTargetKey && firstOpen) {
        setSelectedTargetKey(targetKey(firstOpen))
        setRequestedAmount(String(firstOpen.eligibleAmount))
      }
    } catch (err) {
      if (isCurrentSession()) setAppealsError(err instanceof Error ? err.message : "Could not load financial appeals.")
    } finally {
      if (isCurrentSession()) setAppealsLoading(false)
    }
  }

  async function loadRefunds() {
    if (!isCurrentSession()) return
    setRefundState("loading")
    try {
      const refunds = await appealsApi.listMyRefunds()
      if (!isCurrentSession()) return
      if (!Array.isArray(refunds)) throw new Error("Invalid Payment Service refund list.")
      setRefundsById(Object.fromEntries(refunds.map((refund) => [refund.refundRequestId, refund])))
      setRefundState("ready")
    } catch {
      if (isCurrentSession()) setRefundState("error")
    }
  }

  useEffect(() => {
    void loadAppeals()
    void loadRefunds()

  }, [generation])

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
      if (!isCurrentSession()) return
      showUiToast(
        created.isReplayed ? "Appeal already recorded" : "Appeal submitted",
        `Appeal ${created.appealNumber} is now ${created.status}.`,
      )
      setAppealReason("")
      setAppealEvidenceUrl("")
      setAppealIdempotencyKey(crypto.randomUUID())
      await loadAppeals()
    } catch (err) {
      if (!isCurrentSession()) return
      const msg = err instanceof Error ? err.message : "Could not submit financial appeal."
      setAppealsError(msg)
      showUiToast("Appeal submission failed", msg, "error")
    } finally {
      if (isCurrentSession()) setSubmittingAppeal(false)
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
    const status = refundState === "ready" ? refundsById[appeal.refundRequestId]?.status : undefined
    if (!status) {
      const label = refundState === "error" ? "Status unavailable"
        : refundState === "loading" ? "Checking status…" : "Awaiting Payment confirmation"
      return { label, style: REFUND_BADGE_STYLE.NOT_APPLICABLE }
    }
    return {
      label: status.replace(/_/g, " ").toLowerCase(),
      style: REFUND_BADGE_STYLE[status] ?? REFUND_BADGE_STYLE.REFUND_REQUESTED,
    }
  }

  return (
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
          <RoundedSelect
            id="appeal-target"
            className="driver-support-select w-full"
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
          </RoundedSelect>
          {targets.length === 0 && !appealsLoading && !appealsError && (
            <p className="mt-1.5 text-sm text-[var(--muted)]">
              No eligible settled parking charges or issued fines were found for your account.
            </p>
          )}
        </div>

        <div>
          <label className="block text-sm font-semibold mb-1.5" htmlFor="appeal-amount">
            Requested adjustment amount (VND)
          </label>
          <GroupedNumberInput
            id="appeal-amount"
            className="input w-full text-sm"
            value={requestedAmount}
            onValueChange={(digits) => {
              setRequestedAmount(digits)
              setAppealIdempotencyKey(crypto.randomUUID())
            }}
            placeholder="e.g. 20,000"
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
            onClick={() => { void loadAppeals(); void loadRefunds() }}
            disabled={appealsLoading || refundState === "loading"}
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
        {refundState === "error" && (
          <div className="flex flex-wrap items-center justify-between gap-2" role="alert">
            <p className="text-[var(--muted)]">Could not load refund status from Payment Service.</p>
            <button type="button" className="btn-outline" onClick={() => void loadRefunds()}>Retry refunds</button>
          </div>
        )}
        {appealsLoading && <p className="text-sm text-[var(--muted)]" role="status">Loading appeals…</p>}
        {!appealsLoading && !appealsError && appeals.length === 0 && (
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
  )
}
