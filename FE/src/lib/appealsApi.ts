import { request } from "./authApi"

const operationServer = (import.meta.env.VITE_RESERVATION_API_BASE_URL ?? "http://localhost:5055").replace(/\/$/, "")
const paymentServer = (import.meta.env.VITE_PAYMENT_API_BASE_URL ?? "http://localhost:5065").replace(/\/$/, "")

export type FinancialAppealTargetType =
  | "PAID_PARKING_FEE"
  | "PAID_CHECKOUT_FINE"
  | "ISSUED_UNPAID_FINE"

export type FinancialAppealStatus = "SUBMITTED" | "IN_REVIEW" | "ACCEPTED" | "REJECTED"

export interface EligibleAppealTarget {
  targetType: FinancialAppealTargetType
  targetId: string
  siteId: string
  tenantId: string
  sessionId: string
  sessionFineId: string | null
  paymentOrderId: string | null
  paymentCollectionId: string | null
  label: string
  fineCode: string | null
  eligibleAmount: number
  refundableRemainingAmount: number
  currency: string
  paymentState: string
  occurredAt: string
  existingAppealId: string | null
  existingAppealStatus: FinancialAppealStatus | null
}

export interface FinancialAppealHistoryEntry {
  id: string
  actorId: string
  actorRole: string
  fromStatus: string | null
  toStatus: string
  action: string
  note: string | null
  createdAt: string
}

export interface FinancialAppeal {
  appealId: string
  appealNumber: string
  tenantId: string
  siteId: string
  driverAccountId: string
  targetType: FinancialAppealTargetType
  targetId: string
  sessionId: string | null
  sessionFineId: string | null
  paymentOrderId: string | null
  paymentCollectionId: string | null
  reason: string
  evidenceUrl: string | null
  requestedAdjustmentAmount: number | null
  approvedAdjustmentAmount: number | null
  status: FinancialAppealStatus
  resolutionMode: string | null
  preCutoffWaivedAmount: number
  outstandingAdjustmentAmount: number
  refundRequestId: string | null
  refundStatus: string | null
  escalatedToOwner: boolean
  decisionNote: string | null
  decidedBy: string | null
  decidedAt: string | null
  createdAt: string
  updatedAt: string
  history?: FinancialAppealHistoryEntry[] | null
  isReplayed?: boolean
}

export interface SubmitFinancialAppealPayload {
  targetType: FinancialAppealTargetType
  targetId: string
  sessionFineId?: string | null
  reason: string
  evidenceUrl?: string | null
  requestedAdjustmentAmount?: number | null
}

export interface PaymentRefundRecord {
  refundRequestId: string
  tenantId: string
  paymentOrderId: string
  sourceCollectionId: string | null
  sourceReferenceType: string | null
  sourceReferenceId: string | null
  refundReasonCode: string | null
  amount: number
  reason: string
  evidenceUrl: string | null
  status: "REFUND_REQUESTED" | "REFUND_APPROVED" | "REFUND_SUBMITTED" | "REFUND_COMPLETED" | "REJECTED" | string
  approvedBy: string | null
  handledByOwner: boolean
  createdAt: string
  updatedAt: string
}

async function opsCall<T>(path: string, method = "GET", body?: unknown, headers?: Record<string, string>): Promise<T> {
  const response = await request<{ success: boolean; data: T }>(path, method, body, "/api/v1", operationServer, headers)
  if (!response.success || response.data == null) throw new Error("Operations Service returned no appeal result.")
  return response.data
}

async function payCall<T>(path: string, method = "GET", body?: unknown): Promise<T> {
  const response = await request<{ success: boolean; data: T }>(path, method, body, "/api/v1", paymentServer)
  if (!response.success || response.data == null) throw new Error("Payment Service returned no refund result.")
  return response.data
}

export const appealsApi = {
  listEligibleTargets: () => opsCall<EligibleAppealTarget[]>("/me/appeals/eligible-targets"),
  listMine: () => opsCall<FinancialAppeal[]>("/me/appeals"),
  getMine: (appealId: string) => opsCall<FinancialAppeal>(`/me/appeals/${encodeURIComponent(appealId)}`),
  submit: (payload: SubmitFinancialAppealPayload, idempotencyKey: string) =>
    opsCall<FinancialAppeal>("/me/appeals", "POST", payload, { "Idempotency-Key": idempotencyKey }),

  listSiteAppeals: (siteId: string, status?: string) => {
    const query = status ? `?status=${encodeURIComponent(status)}` : ""
    return opsCall<FinancialAppeal[]>(`/sites/${encodeURIComponent(siteId)}/appeals${query}`)
  },
  startReview: (siteId: string, appealId: string) =>
    opsCall<FinancialAppeal>(`/sites/${encodeURIComponent(siteId)}/appeals/${encodeURIComponent(appealId)}/review`, "POST"),
  escalate: (siteId: string, appealId: string, note?: string) =>
    opsCall<FinancialAppeal>(`/sites/${encodeURIComponent(siteId)}/appeals/${encodeURIComponent(appealId)}/escalate`, "POST", { note }),
  decide: (
    siteId: string,
    appealId: string,
    body: { decision: "ACCEPTED" | "REJECTED"; approvedAdjustmentAmount?: number; decisionNote: string },
  ) =>
    opsCall<FinancialAppeal>(`/sites/${encodeURIComponent(siteId)}/appeals/${encodeURIComponent(appealId)}/decide`, "POST", body),

  getMyRefund: (refundId: string) => payCall<PaymentRefundRecord>(`/me/refunds/${encodeURIComponent(refundId)}`),
  listMyRefunds: (orderId?: string) => {
    const query = orderId ? `?orderId=${encodeURIComponent(orderId)}` : ""
    return payCall<PaymentRefundRecord[]>(`/me/refunds${query}`)
  },
  transitionRefund: (refundId: string, status: string, handledByOwner = false) =>
    payCall<PaymentRefundRecord>(`/refunds/${encodeURIComponent(refundId)}/transition`, "POST", { status, handledByOwner }),
}
