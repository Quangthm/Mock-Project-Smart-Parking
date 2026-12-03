import { useEffect, useState } from "react"
import { CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts"
import { getSessionGeneration } from "../../../lib/authApi"
import { loadParkingRevenue } from "../../../lib/parkingRevenueApi"
import { ParkingRevenueTable } from "./ParkingRevenueTable"
import { useRevenueReport } from "./useRevenueReport"

type Site = { id: string; name: string }
type Summary = Awaited<ReturnType<typeof loadParkingRevenue>>
type TrendPoint = { month: string; Collected: number; Refunded: number }

const monthName = new Intl.DateTimeFormat("en-GB", { month: "short", year: "numeric", timeZone: "UTC" })
const vietnamDate = new Intl.DateTimeFormat("sv-SE", { timeZone: "Asia/Ho_Chi_Minh", dateStyle: "short" })
const compactAmount = new Intl.NumberFormat("en", { notation: "compact", maximumFractionDigits: 1 })

function recentMonths() {
  const today = vietnamDate.format(new Date())
  const [year, month] = today.split("-").map(Number)
  return Array.from({ length: 6 }, (_, index) => {
    const first = new Date(Date.UTC(year, month - 6 + index, 1))
    const last = new Date(Date.UTC(year, month - 5 + index, 0))
    return {
      label: monthName.format(first),
      period: { from: first.toISOString().slice(0, 10), to: index === 5 ? today : last.toISOString().slice(0, 10) },
    }
  })
}

const errorMessage = "Could not load parking revenue. Please try again."

export function OwnerRevenueOverview({ site, generation, onOpenFinancial }: {
  site: Site | undefined
  generation: number
  onOpenFinancial: () => void
}) {
  return <section className="card min-w-0 space-y-5 p-4 sm:p-6" aria-labelledby="owner-revenue-heading">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <h2 id="owner-revenue-heading" className="text-lg font-semibold">Parking revenue</h2>
      <button type="button" className="btn-outline" onClick={onOpenFinancial}>Open Financial</button>
    </div>
    {site ? <SiteRevenue key={JSON.stringify([site.id, generation])} site={site} generation={generation} />
      : <p className="text-sm text-[var(--muted)]">Select a site to view its revenue and six-month trend.</p>}
  </section>
}

function SiteRevenue({ site, generation }: { site: Site; generation: number }) {
  const [months] = useState(recentMonths)
  const [trend, setTrend] = useState<"idle" | "visible" | "hidden">("idle")
  const showTrend = trend === "visible"
  const current = months[5]
  const { result, refresh } = useRevenueReport({ site, period: current.period, generation }, loadParkingRevenue, errorMessage)
  const summary = result && "summary" in result ? result.summary : null

  return <>
    <div className="flex flex-wrap items-center justify-between gap-2">
      <p className="min-w-0 break-words text-sm text-[var(--muted)]">{site.name} · {current.label} to date (Vietnam time){summary ? ` · ${summary.currency}` : ""}</p>
      <button type="button" className="btn-outline" disabled={!result} onClick={() => { setTrend("idle"); refresh() }}>
        {result && "error" in result ? "Retry" : "Refresh"}
      </button>
    </div>
    {!result && <p role="status" className="text-sm text-[var(--muted)]">Loading revenue…</p>}
    {result && "error" in result && <p role="alert" className="text-sm text-[var(--badge-danger-strong)]">{result.error}</p>}
    {summary && <ParkingRevenueTable summary={summary} />}
    <div className="space-y-3 border-t border-[var(--border)] pt-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h3 className="font-semibold">Revenue trend</h3>
          <p className="text-sm text-[var(--muted)]">Parking payments and refunds over six months.</p>
        </div>
        {summary && <button type="button" className="btn-outline" aria-expanded={showTrend} onClick={() => setTrend(showTrend ? "hidden" : "visible")}>
          {showTrend ? "Hide trend" : trend === "idle" ? "Load trend" : "Show trend"}
        </button>}
      </div>
      {trend !== "idle" && summary && <ParkingRevenueTrend siteId={site.id} generation={generation} months={months} current={summary} visible={showTrend} />}
    </div>
  </>
}

function ParkingRevenueTrend({ siteId, generation, months, current, visible }: {
  siteId: string; generation: number; months: ReturnType<typeof recentMonths>; current: Summary; visible: boolean
}) {
  const [points, setPoints] = useState<TrendPoint[] | null>(null)
  const [error, setError] = useState(false)
  const [attempt, setAttempt] = useState(0)
  const currency = current.currency

  useEffect(() => {
    const controller = new AbortController()
    const isCurrent = () => !controller.signal.aborted && generation === getSessionGeneration()
    async function loadTrend() {
      const values: TrendPoint[] = []
      try {
        for (const [index, month] of months.entries()) {
          if (!isCurrent()) return
          const summary = index === months.length - 1 ? current : await loadParkingRevenue(siteId, month.period, controller.signal)
          if (summary.currency !== currency) throw new Error("Currency mismatch in parking revenue trend.")
          values.push({
            month: month.label,
            Collected: summary.categories.reduce((total, row) => total + row.collectedAmount, 0),
            Refunded: summary.categories.reduce((total, row) => total + row.refundedAmount, 0),
          })
        }
        if (isCurrent()) setPoints(values)
      } catch {
        if (isCurrent()) setError(true)
      }
    }
    void loadTrend()
    return () => controller.abort()
  }, [siteId, generation, months, current, currency, attempt])

  if (!visible) return null
  if (error) return <div className="flex flex-wrap items-center gap-3">
    <p role="alert" className="text-sm text-[var(--badge-danger-strong)]">Could not load the six-month trend.</p>
    <button type="button" className="btn-outline" onClick={() => { setError(false); setAttempt(value => value + 1) }}>Retry trend</button>
  </div>
  if (!points) return <p role="status" className="text-sm text-[var(--muted)]">Loading six-month trend…</p>

  return <figure className="min-w-0">
    <figcaption className="mb-3 flex flex-wrap gap-x-5 gap-y-1 text-sm text-[var(--muted)]">
      <span className="font-semibold text-[var(--primary)]">Collected</span><span>Refunded (dashed)</span><span>{currency} · Vietnam time</span>
    </figcaption>
    <div className="h-60 min-w-0">
      <ResponsiveContainer width="100%" height="100%">
        <LineChart data={points} accessibilityLayer margin={{ right: 15 }}>
          <CartesianGrid vertical={false} stroke="var(--border)" />
          <XAxis dataKey="month" tickFormatter={label => label.split(" ")[0]} tick={{ fontSize: 12 }} tickMargin={8} />
          <YAxis width={46} tickFormatter={amount => compactAmount.format(Number(amount))} tick={{ fontSize: 12 }} allowDecimals={false} />
          <Tooltip formatter={value => `${Number(value).toLocaleString("en-VN")} ${currency}`} />
          <Line dataKey="Collected" stroke="var(--primary)" strokeWidth={2} dot={{ r: 3 }} isAnimationActive={false} />
          <Line dataKey="Refunded" stroke="var(--muted)" strokeWidth={2} strokeDasharray="5 4" dot={false} isAnimationActive={false} />
        </LineChart>
      </ResponsiveContainer>
    </div>
  </figure>
}
