import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { monthlyPassExpiry } from "../../../lib/monthlyPassConfirmation"
import type { PassSubscriptionStatus } from "../../../lib/passSubscriptionsApi"
import "../booking/reservation-checkout.css"

const messages: Record<PassSubscriptionStatus["state"], string> = {
  PENDING_AUTHORIZATION: "We’re verifying your account.",
  PENDING_ORDER: "We’re preparing your payment order.",
  PENDING_PAYMENT: "Waiting for payment confirmation and pass activation.",
  ACTIVE: "Your monthly parking pass is active.",
  EXPIRED: "This pass purchase request has expired.",
  REFUND_REQUESTED: "A refund was requested. Your pass has not been activated.",
  DENIED: "This account is not eligible to purchase the pass.",
  FAILED_DEPENDENCY: "We couldn’t complete the purchase. Please check the status again.",
}

type Check = "passed" | "checking" | "failed" | "pending"
const checkLabels: Record<Check, string> = {
  passed: "Passed", checking: "In progress", failed: "Not completed", pending: "Pending",
}
const checkIcons = { passed: "check-circle", checking: "clock", failed: "x", pending: "clock" } as const

export function MonthlyPassProgress({ status, error }: { status: PassSubscriptionStatus | null; error?: string }) {
  const state = status?.state
  const active = state === "ACTIVE"
  const ready = Boolean(status?.paymentOrderId)
  const awaitingPayment = state === "PENDING_PAYMENT"
  const failed = state === "EXPIRED" || state === "REFUND_REQUESTED" || state === "DENIED" || state === "FAILED_DEPENDENCY"
  const tone = active ? "success" : failed || error ? "error" : "loading"
  const accountPassed = state === "PENDING_ORDER" || awaitingPayment || ready || active
  const checks: Array<[string, Check]> = [
    ["Verify account", accountPassed ? "passed" : state === "DENIED" ? "failed" : !failed && !error ? "checking" : "pending"],
    ["Prepare payment", ready || active ? "passed" : state === "PENDING_ORDER" || awaitingPayment ? "checking" : "pending"],
    ["Confirm payment & activate pass", active ? "passed" : ready && failed ? "failed" : ready ? "checking" : "pending"],
  ]
  const completed = checks.filter(([, check]) => check === "passed").length
  const expiry = active ? monthlyPassExpiry(status?.expireAt ?? null) : null

  return <section className="grid gap-4" lang="en">
    <div className="reservation-progress-status" role={error ? "alert" : "status"} data-tone={tone}>
      <span className="reservation-progress-indicator" key={tone} aria-hidden="true">
        <UntitledIcon name={tone === "error" ? "x" : tone === "success" ? "check" : "clock"} size={23} />
      </span>
      <div>
        <p>{error || (state ? messages[state] : "Checking your monthly parking pass…")}</p>
        {expiry && <p className="mt-1! text-sm font-normal text-[var(--muted)]">Valid until {expiry}</p>}
      </div>
    </div>
    <div className="reservation-checks">
      <div className="reservation-checks-header">
        <h4>Monthly pass checks</h4>
        <span>{completed} of {checks.length} passed</span>
      </div>
      <dl className="reservation-checks-grid">
        {checks.map(([label, check]) => <div key={label}>
          <dt>{label}</dt>
          <dd key={check} data-tone={check === "passed" ? "success" : check === "failed" ? "error" : undefined}>
            <UntitledIcon name={checkIcons[check]} size={15} aria-hidden="true" /> {checkLabels[check]}
          </dd>
        </div>)}
      </dl>
    </div>
  </section>
}
