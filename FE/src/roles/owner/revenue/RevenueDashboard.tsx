import { useState, useSyncExternalStore } from "react"
import { ParkingDateField } from "../../../components/forms/ParkingDateField"
import { PageHeader } from "../../../components/ui/PageHeader"
import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import { useApp } from "../../../context/AppContext"
import { getSessionGeneration, subscribeAuthSession } from "../../../lib/authApi"
import { passPlansApi, type RevenuePeriod } from "../../../lib/passPlansApi"
import { loadParkingRevenue } from "../../../lib/parkingRevenueApi"
import type { Site } from "../../../lib/parkingApi"
import { SiteAppealsReviewPanel } from "../../operator/tickets/SiteAppealsReviewPanel"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { ParkingRevenueTable, parkingRevenueMetrics } from "./ParkingRevenueTable"
import { useRevenueReport } from "./useRevenueReport"

type SiteOption = Pick<Site, "id" | "name">
type ReportProps = { site: SiteOption; period: RevenuePeriod; generation: number }

export function RevenueDashboard({ selectedSiteId, sites }: { selectedSiteId: string; sites: SiteOption[] }) {
  const { user } = useApp()
  const generation = useSyncExternalStore(subscribeAuthSession, getSessionGeneration)
  if (user?.role !== "owner") return null

  return <OwnerRevenue key={JSON.stringify([user.id, generation, selectedSiteId])}
    selectedSiteId={selectedSiteId} sites={sites} generation={generation} />
}

function OwnerRevenue({ selectedSiteId, sites, generation }: {
  selectedSiteId: string; sites: SiteOption[]; generation: number
}) {
  const [siteId, setSiteId] = useState(selectedSiteId === "all" && sites.length === 1 ? sites[0].id : selectedSiteId)
  const [filtersOpen, setFiltersOpen] = useState(!sites.some(site => site.id === siteId) || sites.length === 1)
  const [showCases, setShowCases] = useState(false)
  const [dates, setDates] = useState<RevenuePeriod>({ from: "", to: "" })
  const [period, setPeriod] = useState(dates)
  const site = sites.find((item) => item.id === siteId)
  const invalidDates = Boolean(dates.from && dates.to && dates.from > dates.to)
  const unapplied = dates.from !== period.from || dates.to !== period.to
  const reportKey = JSON.stringify([site?.id, period.from, period.to])
  const activeFilters = Number(Boolean(site)) + Number(Boolean(period.from)) + Number(Boolean(period.to))

  return (
    <div className="space-y-6">
      <PageHeader eyebrow={site?.name} title="Financial & Revenue Center" description="Review collections, settled charges, and refunds for your parking sites." />

      <section className="card space-y-4 p-4 sm:p-6" aria-label="Financial filters">
        <details className="group" open={filtersOpen} onToggle={event => setFiltersOpen(event.currentTarget.open)}>
          <summary className="flex min-h-11 cursor-pointer list-none items-center justify-between gap-3 rounded-lg text-sm font-semibold focus-visible:outline-2 focus-visible:outline-offset-4 [&::-webkit-details-marker]:hidden">
            <span className="flex items-center gap-2"><UntitledIcon name="filter" size={17} /> Filters {activeFilters > 0 && <span className="text-[var(--muted)]">({activeFilters})</span>}</span>
            <span aria-hidden="true" className="group-open:rotate-180"><UntitledIcon name="chevron-down" size={18} /></span>
          </summary>
        <form className="mt-4 grid items-end gap-4 border-t border-[var(--border)] pt-4 md:grid-cols-2 xl:grid-cols-[1.4fr_1fr_1fr_auto]"
          onSubmit={(event) => { event.preventDefault(); if (!invalidDates && unapplied) setPeriod(dates) }}>
          <label className="grid gap-2 text-sm font-semibold">
            Parking site
            <RoundedSelect className="input w-full" value={site?.id ?? ""} onChange={(event) => setSiteId(event.target.value)}>
              <option value="">Choose a parking site</option>
              {sites.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}
            </RoundedSelect>
          </label>
          <ParkingDateField popup label="From date" value={dates.from} max={dates.to || undefined}
            onChange={(from) => setDates({ ...dates, from })} />
          <ParkingDateField popup label="To date" value={dates.to} min={dates.from || undefined}
            onChange={(to) => setDates({ ...dates, to })} />
          <div className="flex flex-wrap gap-2">
            <button type="submit" className="btn-primary min-h-11" disabled={invalidDates || !unapplied}>Apply dates</button>
            <button type="button" className="btn-outline min-h-11" disabled={!dates.from && !dates.to && !period.from && !period.to}
              onClick={() => { const empty = { from: "", to: "" }; setDates(empty); setPeriod(empty) }}>Clear dates</button>
          </div>
          {invalidDates && <p role="alert" className="text-sm text-[var(--badge-danger-strong)] md:col-span-2 xl:col-span-4">
            The start date must be on or before the end date.
          </p>}
        </form>
        </details>
        {!site && (
          <p className="rounded-xl border border-dashed border-[var(--border)] p-5 text-sm text-[var(--muted)]" role="status">
            {sites.length ? "Choose a site to view its revenue." : "No parking sites are available for reporting."}
          </p>
        )}
      </section>

      {site && (
        <div key={reportKey} className="space-y-5">
          <ParkingRevenueReport site={site} period={period} generation={generation} />
          <MonthlyPassReport site={site} period={period} generation={generation} />
        </div>
      )}
      {site && <details key={site.id} className="card p-4" open={showCases} onToggle={event => setShowCases(event.currentTarget.open)}>
        <summary className="cursor-pointer font-semibold">Financial appeals and general support</summary>
        {showCases && <div className="mt-4"><SiteAppealsReviewPanel siteId={site.id} isOwner /></div>}
      </details>}
    </div>
  )
}

function MonthlyPassReport(props: ReportProps) {
  const { site, period } = props
  const { result, refresh } = useRevenueReport(props, passPlansApi.monthlyRevenue, "Could not load monthly pass revenue. Please try again.")
  const periodLabel = [
    period.from && "From " + period.from,
    period.to && "Through " + period.to,
  ].filter(Boolean).join(" · ") || "All order dates"
  const summary = result && "summary" in result ? result.summary : null
  const metrics = summary ? [
    { label: "Collected", amount: summary.collectedAmount },
    { label: "Pending refunds", amount: summary.pendingRefundAmount },
    { label: "Refunded", amount: summary.refundedAmount },
  ] : []

  return (
    <section className="card space-y-4 p-4 sm:p-6" aria-labelledby="monthly-pass-revenue">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="min-w-0">
          <h2 id="monthly-pass-revenue" className="text-lg font-semibold">Monthly pass revenue</h2>
          <p className="break-words text-sm text-[var(--muted)]">{site.name} · {periodLabel}</p>
          <p className="text-sm text-[var(--muted)]">Order creation dates (Vietnam time).</p>
        </div>
        <button type="button" className="btn-outline" disabled={!result} onClick={refresh}>
          {result && "error" in result ? "Retry" : "Refresh"}
        </button>
      </div>
      {!result && <p role="status" className="text-sm text-[var(--muted)]">Loading monthly pass revenue…</p>}
      {result && "error" in result && <p role="alert" className="text-sm text-[var(--badge-danger-strong)]">{result.error}</p>}
      {summary && (
        <dl className="grid gap-3 sm:grid-cols-3">
          {metrics.map(({ label, amount }) => (
            <div key={label} className="min-w-0 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4">
              <dt className="text-sm font-medium text-[var(--muted)]">{label}</dt>
              <dd className="mt-1 break-words text-xl font-semibold tabular-nums">
                {amount.toLocaleString("en-VN")} <span className="text-sm">{summary.currency}</span>
              </dd>
            </div>
          ))}
        </dl>
      )}
    </section>
  )
}

function ParkingRevenueReport(props: ReportProps) {
  const { result, refresh } = useRevenueReport(props, loadParkingRevenue, "Could not load parking revenue. Please try again.")
  const summary = result && "summary" in result ? result.summary : null
  const periodLabel = [props.period.from && `From ${props.period.from}`, props.period.to && `Through ${props.period.to}`]
    .filter(Boolean).join(" · ") || "All dates"

  return (
    <section className="card space-y-4 p-4 sm:p-6" aria-labelledby="parking-revenue">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="min-w-0">
          <h2 id="parking-revenue" className="text-lg font-semibold">Reservation and walk-in revenue</h2>
          <p className="break-words text-sm text-[var(--muted)]">{props.site.name} · {periodLabel}</p>
        </div>
        <button type="button" className="btn-outline" disabled={!result} onClick={refresh}>
          {result && "error" in result ? "Retry" : "Refresh"}
        </button>
      </div>
      <p className="text-sm text-[var(--muted)]">Payments and completed refunds appear on their recorded dates. Pending refunds are grouped by request date (Vietnam time).</p>
      {!result && <p role="status" className="text-sm text-[var(--muted)]">Loading parking revenue…</p>}
      {result && "error" in result && <p role="alert" className="text-sm text-[var(--badge-danger-strong)]">{result.error}</p>}
      {summary && <>
        <dl className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
          {parkingRevenueMetrics.map(({ label, key }) => <div key={key} className="min-w-0 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4">
            <dt className="text-sm font-medium text-[var(--muted)]">{label}</dt>
            <dd className="mt-2 break-words text-xl font-semibold tabular-nums">
              {summary.categories.reduce((total, row) => total + row[key], 0).toLocaleString("en-VN")} <span className="text-sm">{summary.currency}</span>
            </dd>
          </div>)}
        </dl>
        <div className="space-y-3">
          <h3 className="font-semibold">Revenue breakdown <span className="text-sm font-normal text-[var(--muted)]">({summary.currency})</span></h3>
          <ParkingRevenueTable summary={summary} />
        </div>
      </>}
    </section>
  )
}
