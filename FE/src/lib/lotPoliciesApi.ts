import { request } from "./authApi"

const server = (import.meta.env.VITE_RESERVATION_API_BASE_URL ?? "http://localhost:5055").replace(/\/$/, "")

export type ProductFlags = { monthly: boolean; yearly: boolean }
export type PolicyValue = number | boolean | string | ProductFlags | null
export type PolicyValues = Record<string, PolicyValue>

export interface PolicyCatalogueItem {
  key: string
  category: string
  dataType: "integer" | "boolean" | "object" | "string"
  unit: string
  adminDefault: PolicyValue
  adminBounds: { min: number; max: number } | null
  configuredValue: PolicyValue
  effectiveValue: PolicyValue
  source: string
  isConfigurable: boolean
}

export interface PolicyCatalogue {
  activeRevision: number
  activeSince: string
  policies: PolicyCatalogueItem[]
}

export interface PolicyDraft {
  targetRevision: number
  updatedAt: string
  scheduledActivationAt: string | null
  policies: PolicyValues
}

export type PublishPolicy = { mode: "IMMEDIATE" } | { mode: "SCHEDULED"; scheduledAt: string }
export interface PolicyPublication {
  newRevision: number
  status: "ACTIVE" | "SCHEDULED"
  activatedAt: string
}

export interface PolicyRevision {
  revisionNumber: number
  status: string
  effectiveFrom: string
  effectiveTo: string | null
  publishNote: string | null
}

async function call<T>(siteId: string, path: string, method = "GET", body?: unknown, key?: string): Promise<T> {
  const envelope = await request<{ success: boolean; data: T }>(
    `/lots/${encodeURIComponent(siteId)}/policies/${path}`, method, body, "/api/v1", server,
    key ? { "Idempotency-Key": key } : undefined,
  )
  if (!envelope?.success) throw new Error("The policy service could not complete this request.")
  return envelope.data
}

export const lotPoliciesApi = {
  catalogue: (siteId: string) => call<PolicyCatalogue>(siteId, "catalogue"),
  draft: (siteId: string) => call<PolicyDraft | null>(siteId, "draft"),
  saveDraft: (siteId: string, policies: PolicyValues, scheduledActivationAt: string | null) =>
    call<Pick<PolicyDraft, "targetRevision" | "updatedAt">>(siteId, "draft", "PUT", { policies, scheduledActivationAt }),
  publish: (siteId: string, body: PublishPolicy, key: string) =>
    call<PolicyPublication>(siteId, "publish", "POST", body, key),
  revisions: (siteId: string, page: number, pageSize: number) =>
    call<{ totalRevisions: number; items: PolicyRevision[] }>(siteId, `revisions?page=${page}&pageSize=${pageSize}`),
  snapshot: (siteId: string, revision: number) =>
    call<PolicyRevision & { policies: PolicyValues }>(siteId, `revisions/${revision}`),
}
