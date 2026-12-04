import { request } from "./authApi"
import { revenuePeriodQuery, type RevenuePeriod } from "./passPlansApi"

export const parkingRevenueCategories = ["RESERVATION", "WALK_IN", "UNCLASSIFIED"] as const

interface ParkingRevenueCategory {
  category: typeof parkingRevenueCategories[number]
  collectedAmount: number
  settledAmount: number
  pendingRefundAmount: number
  refundedAmount: number
}

interface ParkingRevenueSummary {
  siteId: string
  currency: string
  categories: ParkingRevenueCategory[]
}

const server = (import.meta.env.VITE_PAYMENT_API_BASE_URL ?? "http://localhost:5065").replace(/\/$/, "")

export async function loadParkingRevenue(siteId: string, period: RevenuePeriod, signal: AbortSignal) {
  const query = revenuePeriodQuery(period).toString()
  const path = `/payments/owners/lots/${encodeURIComponent(siteId)}/parking-revenue-summary`
  const response = await request<{ success: boolean; data: ParkingRevenueSummary }>(
    query ? `${path}?${query}` : path, "GET", undefined, "/api/v1", server, undefined, { signal },
  )
  const summary = response?.data
  if (response?.success !== true || typeof summary?.siteId !== "string" ||
      summary.siteId.toLowerCase() !== siteId.toLowerCase() || typeof summary.currency !== "string" ||
      !/^[A-Z]{3}$/.test(summary.currency) || !Array.isArray(summary.categories) ||
      summary.categories.length !== parkingRevenueCategories.length ||
      !parkingRevenueCategories.every((category) => summary.categories.some((row) =>
        row?.category === category &&
        [row.collectedAmount, row.settledAmount, row.pendingRefundAmount, row.refundedAmount]
          .every((amount) => Number.isFinite(amount) && amount >= 0)))) {
    throw new Error("Payment Service returned an invalid parking revenue summary.")
  }
  return summary
}
