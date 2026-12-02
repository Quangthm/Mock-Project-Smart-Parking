import { request } from "./authApi"

const operationsUrl = import.meta.env.VITE_RESERVATION_API_BASE_URL ?? "http://localhost:5055"
const paymentUrl = import.meta.env.VITE_PAYMENT_API_BASE_URL ?? "http://localhost:5065"
const demoLotSiteId = "b0000000-0000-4000-8000-000000000001"

export function resolvePassServiceSiteId(siteId: string) {
  return siteId === "lot-001" ? demoLotSiteId : siteId
}

export const passVehicleTypes = ["CAR", "MOTORCYCLE", "OVERSIZED"] as const
export type PassVehicleType = typeof passVehicleTypes[number]
export type PassProductType = "MONTHLY" | "YEARLY"
export const passVehicleLabels: Record<PassVehicleType, string> = {
  CAR: "Car", MOTORCYCLE: "Motorcycle", OVERSIZED: "Oversized vehicle",
}

interface Coverage {
  dayCovered: boolean
  nightCovered: boolean
  excludedZoneIds: string[]
}

interface PassDraft {
  zoneId: string | null
  vehicleTypes: PassVehicleType[]
  ordinaryCoverageRules: Coverage
  isAvailableOnly: true
}

export interface PassPlan extends Omit<PassDraft, "ordinaryCoverageRules" | "isAvailableOnly"> {
  planId: string | null
  productType: PassProductType
  status: string
  isEnabled: boolean
  hasDraft: boolean
  activeRevision: number
  ordinaryCoverageRules: Coverage | null
  financialReadiness: {
    hasCompleteFinancialTerms: boolean
    financialTermRevision: number | null
    blockedReason: string | null
  }
}

export interface PassOffer {
  planId: string
  planRevision: number
  financialTermId: string
  financialTermRevision: number
  productType: PassProductType
  vehicleType: PassVehicleType
  fullPeriodPrice: number
  currency: string
  zoneId: string | null
  ordinaryCoverageRules: Coverage
}

interface MonthlyPassRevenueSummary {
  siteId: string
  currency: string
  collectedAmount: number
  pendingRefundAmount: number
  refundedAmount: number
}

export type RevenuePeriod = { from: string; to: string }

export function revenuePeriodQuery(period: RevenuePeriod) {
  const query = new URLSearchParams()
  if (period.from) query.set("from", new Date(`${period.from}T00:00:00+07:00`).toISOString())
  if (period.to) {
    const end = new Date(`${period.to}T23:59:59.999+07:00`).toISOString()
    query.set("to", end.replace(".999Z", ".999999Z"))
  }
  return query
}

async function call<T>(server: string, path: string, method = "GET", body?: unknown, key?: string, signal?: AbortSignal) {
  const result = await request<{ success: boolean; data: T }>(
    path, method, body, "/api/v1", server.replace(/\/$/, ""), key ? { "Idempotency-Key": key } : undefined,
    signal ? { signal } : "json",
  )
  if (!result?.success || result.data == null) throw new Error("Pass service returned no result.")
  return result.data
}

const plansPath = (siteId: string) => `/lots/${encodeURIComponent(siteId)}/pass-plans`

export const passPlansApi = {
  monthlyRevenue: async (siteId: string, period: RevenuePeriod, signal: AbortSignal) => {
    const query = revenuePeriodQuery(period)
    query.set("productType", "MONTHLY")
    const result = await call<MonthlyPassRevenueSummary>(
      paymentUrl, `/payments/owners/lots/${encodeURIComponent(siteId)}/pass-revenue-summary?${query}`,
      "GET", undefined, undefined, signal,
    )
    if (typeof result.siteId !== "string" || result.siteId.toLowerCase() !== siteId.toLowerCase() ||
      typeof result.currency !== "string" || !/^[A-Z]{3}$/.test(result.currency) ||
      ![result.collectedAmount, result.pendingRefundAmount, result.refundedAmount].every(Number.isFinite)) {
      throw new Error("Payment Service returned an invalid revenue summary.")
    }
    return result
  },
  list: (siteId: string) => call<{ plans: PassPlan[] }>(operationsUrl, plansPath(siteId)),
  saveDraft: (siteId: string, product: PassProductType, draft: PassDraft) =>
    call(operationsUrl, `${plansPath(siteId)}/${product}/draft`, "PUT", draft),
  publish: (siteId: string, product: PassProductType, key: string) =>
    call(operationsUrl, `${plansPath(siteId)}/${product}/publish`, "POST", {}, key),
  setEnabled: (siteId: string, product: PassProductType, isEnabled: boolean, revision: number) =>
    call(operationsUrl, `${plansPath(siteId)}/${product}/enablement`, "PATCH", { isEnabled, expectedPlanRevision: revision }),
  saveMonthlyPrices: (siteId: string, planId: string, revision: number, prices: { vehicleType: PassVehicleType; fullPeriodPrice: number }[], key: string) =>
    call(paymentUrl, `/pricing${plansPath(siteId)}/${encodeURIComponent(planId)}/financial-terms`, "PUT", {
      productType: "MONTHLY", planRevision: revision, currency: "VND", vehiclePrices: prices,
      refundPolicy: { voluntaryBeforeStartPercent: 100, voluntaryInPeriodPercent: 50, facilityClosurePercent: 100, roundingMode: "HALF_UP_THOUSAND" },
    }, key),
  offers: (siteId: string) =>
    call<{ offers: PassOffer[]; yearlyBlockedByQ05: boolean }>(
      operationsUrl,
      `/sites/${encodeURIComponent(resolvePassServiceSiteId(siteId))}/pass-offers`,
    ),
}
