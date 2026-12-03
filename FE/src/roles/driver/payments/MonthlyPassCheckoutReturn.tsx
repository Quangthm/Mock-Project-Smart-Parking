import { useEffect, useState } from "react"
import { useNavigate } from "react-router-dom"
import { BrandLogo, BrandWordmark } from "../../../components/brand/BrandLogo"
import { useApp } from "../../../context/AppContext"
import { getSessionGeneration } from "../../../lib/authApi"
import { announceMonthlyPassActivation, isMonthlyPassPending, type MonthlyPassReturnReference } from "../../../lib/monthlyPassConfirmation"
import { passSubscriptionsApi, type PassSubscriptionStatus } from "../../../lib/passSubscriptionsApi"
import { MonthlyPassProgress } from "../subcriptions/MonthlyPassProgress"

export function MonthlyPassCheckoutReturn({ orderId, reference }: {
  orderId: string
  reference: MonthlyPassReturnReference
}) {
  const { setView } = useApp()
  const navigate = useNavigate()
  const { requestId, siteName } = reference
  const [status, setStatus] = useState<PassSubscriptionStatus | null>(null)
  const [error, setError] = useState("")
  const [retry, setRetry] = useState(0)
  const [canRetry, setCanRetry] = useState(false)

  useEffect(() => {
    let active = true
    let timer: number | undefined
    let attempts = 0
    const generation = getSessionGeneration()
    const current = () => active && generation === getSessionGeneration()

    async function check() {
      attempts++
      try {
        const next = await passSubscriptionsApi.status(requestId)
        if (!current()) return
        if (next.requestId.toLowerCase() !== requestId.toLowerCase() ||
            next.paymentOrderId?.toLowerCase() !== orderId.toLowerCase()) {
          setStatus(null)
          setError("The returned payment order could not be matched to your monthly pass.")
          setCanRetry(true)
          return
        }
        setStatus(next)
        setError("")
        if (!isMonthlyPassPending(next.state)) {
          announceMonthlyPassActivation(next, siteName)
          return
        }
      } catch {
        if (!current()) return
        if (attempts >= 20) setError("Could not check your monthly pass. Please check again.")
      }
      if (attempts < 20) timer = window.setTimeout(check, 1500)
      else setCanRetry(true)
    }

    setCanRetry(false)
    setError("")
    void check()
    return () => { active = false; window.clearTimeout(timer) }
  }, [orderId, requestId, retry, siteName])

  return <main className="payment-result-page" lang="en">
    <section className="card payment-result-card">
      <div className="payment-result-brand">
        <BrandLogo height={38} />
        <BrandWordmark height={21} />
      </div>
      <h1>Monthly pass progress</h1>
      <MonthlyPassProgress status={status} error={error} />
      <div className="payment-result-actions">
        {canRetry && <button type="button" className="btn-primary" onClick={() => setRetry(value => value + 1)}>Check status again</button>}
        <button type="button" className="btn-outline" onClick={() => {
          setView("driver")
          navigate("/")
        }}>Back to SmartParking</button>
      </div>
    </section>
  </main>
}
