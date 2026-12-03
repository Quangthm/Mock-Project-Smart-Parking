import { AuthApiError, request } from "../../../lib/authApi"

export type AuditFilters = {
  search?: string
  actorId?: string
  actorRole?: string
  action?: string
  originatingService?: string
  resourceType?: string
  resourceId?: string
  lotId?: string
  from?: string
  to?: string
}

export type AuditEvent = {
  id: string
  originatingService: string
  eventId: string
  actorId: string
  actorRole: string
  action: string
  resourceType: string
  resourceId: string
  occurredAt: string
  projectedAt: string
}

export type AuditPage = {
  items: AuditEvent[]
  totalCount: number
  page: number
  pageSize: number
  totalPages: number
  readModel: { notice: string }
}

const baseUrl = (import.meta.env.VITE_NOTIFICATION_API_BASE_URL?.trim() || "http://localhost:5068").replace(/\/+$/, "")
const collection = "/audit-projections"

export function auditErrorMessage(error: unknown) {
  if (error instanceof AuthApiError) {
    if (error.status === 401) return "Your session has expired. Sign in again to view the audit log."
    if (error.status === 403) return "Only administrators can access the audit log."
    if (error.status === 404) return "The requested audit resource could not be found."
  }
  return "Audit data could not be loaded. Please try again."
}

export const auditApi = {
  async list(filters: AuditFilters, page: number) {
    const query = new URLSearchParams({ page: String(page), pageSize: "20" })
    for (const [key, raw] of Object.entries(filters)) {
      const value = raw.trim()
      if (!value) continue
      if (key === "from" || key === "to") {
        const time = key === "from" ? "00:00:00" : "23:59:59.999"
        query.set(key, new Date(`${value}T${time}`).toISOString().replace(/\.999Z$/, ".9999999Z"))
      } else {
        query.set(key, value)
      }
    }
    const response = await request<{ success: boolean; data: AuditPage }>(
      `${collection}?${query}`, "GET", undefined, "/api/v1", baseUrl,
    )
    if (!response?.success || !Array.isArray(response.data?.items)) throw new Error("Invalid audit page response.")
    return response.data
  },

  async detail(id: string) {
    const response = await request<{ success: boolean; data: AuditEvent }>(
      `${collection}/${encodeURIComponent(id)}`, "GET", undefined, "/api/v1", baseUrl,
    )
    if (!response?.success || response.data?.id !== id) throw new Error("Invalid audit detail response.")
    return response.data
  },
}
