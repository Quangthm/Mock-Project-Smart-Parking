import { request } from "./authApi"
import { resolvePassServiceSiteId, type PassOffer } from "./passPlansApi"
import { canonicalVietnamesePlate } from "./vehiclesApi"

const operationsUrl = (import.meta.env.VITE_RESERVATION_API_BASE_URL ?? "http://localhost:5055").replace(/\/$/, "")

export interface PassSubscriptionSummary {
  requestId: string
  state: PassSubscriptionStatus["state"]
  siteId: string
  vehicleId: string
  licensePlate: string
  vehicleType: string
  planId: string | null
  productType: "MONTHLY" | "YEARLY" | null
  amount: number | null
  currency: string | null
  activeAt: string | null
  expireAt: string | null
  paymentExpiresAt: string | null
  paymentOrderId?: string | null
}

export interface PassSubscriptionStatus {
  requestId: string
  state: "PENDING_AUTHORIZATION" | "PENDING_ORDER" | "PENDING_PAYMENT" | "ACTIVE" | "EXPIRED" | "REFUND_REQUESTED" | "DENIED" | "FAILED_DEPENDENCY"
  code: string | null
  paymentOrderId: string | null
  paymentExpiresAt: string | null
  activeAt: string | null
  expireAt: string | null
}

interface Envelope<T> { success: boolean; data: T }

export function findBlockingPassSubscription(
  subscriptions: PassSubscriptionSummary[],
  siteId: string,
  licensePlate: string,
  now = Date.now(),
): PassSubscriptionSummary | undefined {
  const canonicalPlate = canonicalVietnamesePlate(licensePlate)
  return subscriptions.find(subscription => {
    if (subscription.siteId !== siteId ||
      canonicalVietnamesePlate(subscription.licensePlate) !== canonicalPlate) return false
    if (subscription.state === "PENDING_AUTHORIZATION" ||
      subscription.state === "PENDING_ORDER" ||
      subscription.state === "PENDING_PAYMENT") return true
    if (subscription.state !== "ACTIVE") return false
    const activeAt = Date.parse(subscription.activeAt ?? "")
    const expireAt = Date.parse(subscription.expireAt ?? "")
    return !Number.isFinite(activeAt) || !Number.isFinite(expireAt) || activeAt <= now && expireAt > now
  })
}

async function call<T>(path: string, method = "GET", body?: unknown, idempotencyKey?: string): Promise<T> {
  const response = await request<Envelope<T>>(path, method, body, "/api/v1", operationsUrl,
    idempotencyKey ? { "Idempotency-Key": idempotencyKey } : undefined)
  if (!response?.success || response.data == null) throw new Error("OperationService returned no subscription result.")
  return response.data
}

export const passSubscriptionsApi = {
  prepare(siteId: string, vehicleId: string, offer: PassOffer, key: string, demoPurchase = false) {
    return call<PassSubscriptionStatus>("/pass-subscriptions", "POST", {
      siteId: resolvePassServiceSiteId(siteId),
      vehicleId,
      planId: offer.planId,
      planRevision: offer.planRevision,
      financialTermId: offer.financialTermId,
      financialTermRevision: offer.financialTermRevision,
      productType: offer.productType,
      vehicleType: offer.vehicleType,
      idempotencyKey: key,
      demoPurchase,
    }, key)
  },
  status(requestId: string) {
    return call<PassSubscriptionStatus>(`/pass-subscriptions/${encodeURIComponent(requestId)}`)
  },
  mine() {
    return call<PassSubscriptionSummary[]>("/pass-subscriptions")
  },
}
