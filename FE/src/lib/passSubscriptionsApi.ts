import { request } from "./authApi"
import type { PassOffer } from "./passPlansApi"

const operationsUrl = (import.meta.env.VITE_RESERVATION_API_BASE_URL ?? "http://localhost:5055").replace(/\/$/, "")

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

async function call<T>(path: string, method = "GET", body?: unknown, idempotencyKey?: string): Promise<T> {
  const response = await request<Envelope<T>>(path, method, body, "/api/v1", operationsUrl,
    idempotencyKey ? { "Idempotency-Key": idempotencyKey } : undefined)
  if (!response?.success || response.data == null) throw new Error("OperationService returned no subscription result.")
  return response.data
}

export const passSubscriptionsApi = {
  prepare(siteId: string, vehicleId: string, offer: PassOffer, key: string, demoPurchase = false) {
    return call<PassSubscriptionStatus>("/pass-subscriptions", "POST", {
      siteId,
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
}
