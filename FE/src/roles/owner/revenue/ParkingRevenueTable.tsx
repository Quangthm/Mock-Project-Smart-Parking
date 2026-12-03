import { useId } from "react"
import type { loadParkingRevenue } from "../../../lib/parkingRevenueApi"

type Summary = Awaited<ReturnType<typeof loadParkingRevenue>>
const categoryLabels = {
  RESERVATION: "Reservation",
  WALK_IN: "Walk-in",
  UNCLASSIFIED: "Unclassified",
}
export const parkingRevenueMetrics = [
  { label: "Collected", key: "collectedAmount" },
  { label: "Settled charges", key: "settledAmount" },
  { label: "Pending refunds", key: "pendingRefundAmount" },
  { label: "Refunded", key: "refundedAmount" },
] as const

export function ParkingRevenueTable({ summary }: { summary: Summary }) {
  const labelId = useId()
  const rows = summary.categories.filter(row => row.category !== "UNCLASSIFIED" ||
    parkingRevenueMetrics.some(metric => row[metric.key] > 0))

  return <div className="min-w-0 overflow-x-auto rounded-xl border border-[var(--border)] focus-visible:outline-2 focus-visible:outline-offset-2"
    role="region" aria-labelledby={labelId} tabIndex={0}>
    <table className="w-full min-w-[35rem] border-collapse text-sm">
      <caption id={labelId} className="sr-only">Parking revenue by category in {summary.currency}</caption>
      <thead className="border-b border-[var(--border)] bg-[var(--bg)] text-[var(--muted)]">
        <tr>
          <th scope="col" className="px-4 py-3 text-left font-semibold">Category</th>
          {parkingRevenueMetrics.map(metric => <th key={metric.key} scope="col" className="px-4 py-3 text-right font-semibold">{metric.label}</th>)}
        </tr>
      </thead>
      <tbody className="divide-y divide-[var(--border)]">
        {rows.map(row => <tr key={row.category}>
          <th scope="row" className="px-4 py-3 text-left font-medium">{categoryLabels[row.category]}</th>
          {parkingRevenueMetrics.map(metric => <td key={metric.key} className="whitespace-nowrap px-4 py-3 text-right tabular-nums">
            {row[metric.key].toLocaleString("en-VN")}
          </td>)}
        </tr>)}
      </tbody>
    </table>
  </div>
}
