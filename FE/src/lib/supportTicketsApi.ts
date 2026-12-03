import { request } from "./authApi"

const notificationServer = (import.meta.env.VITE_NOTIFICATION_API_BASE_URL ?? "http://localhost:5068").replace(/\/$/, "")

export type SupportTicketCategory =
  | "GENERAL_INQUIRY"
  | "PAYMENT_DISPUTE"
  | "ACCOUNT_RECOVERY"
  | "FACILITY_COMPLAINT"
  | "SYSTEM_BUG"

export type SupportTicketStatus =
  | "OPEN"
  | "IN_PROGRESS"
  | "WAITING_FOR_CUSTOMER"
  | "RESOLVED"
  | "CLOSED"

export interface SupportTicketMessageItem {
  id: string
  ticketId: string
  senderId: string
  senderRole: string
  message: string
  createdAt: string
}

export interface GeneralSupportTicket {
  ticketId: string
  ticketNumber: string
  tenantId: string | null
  siteId: string | null
  requesterId: string
  category: SupportTicketCategory
  subject: string
  description: string
  priority: "LOW" | "MEDIUM" | "HIGH" | "URGENT"
  status: SupportTicketStatus
  assignedTo: string | null
  resolutionNotes: string | null
  resolvedAt: string | null
  createdAt: string
  updatedAt: string
  grantsRefundAuthority: boolean
  messages?: SupportTicketMessageItem[] | null
  isReplayed?: boolean
}

export interface CreateGeneralSupportTicketPayload {
  category: SupportTicketCategory
  subject: string
  description: string
  priority?: "LOW" | "MEDIUM" | "HIGH" | "URGENT"
  siteId?: string | null
  tenantId?: string | null
}

export type ReportedIssueType = "LOST_VEHICLE_CARD" | "COMPLAINT" | "OTHER"

export interface ReportedIssue {
  id: string
  requesterId: string
  siteId: string
  reporterName: string
  reporterPhone: string
  issueType: ReportedIssueType
  description: string
  status: "OPEN" | "RESOLVED"
  resolvedById: string | null
  resolvedByName: string | null
  createdAt: string
  resolvedAt: string | null
}

export interface CreateReportedIssuePayload {
  siteId: string
  reporterName: string
  reporterPhone: string
  issueType: ReportedIssueType
  description: string
}

async function supportCall<T>(path: string, method = "GET", body?: unknown, headers?: Record<string, string>): Promise<T> {
  const response = await request<{ success: boolean; data: T }>(path, method, body, "/api/v1", notificationServer, headers)
  if (!response.success || response.data == null) throw new Error("Notification & Audit Service returned no support ticket result.")
  return response.data
}

export const supportTicketsApi = {
  listMine: (status?: string) => {
    const query = status ? `?status=${encodeURIComponent(status)}` : ""
    return supportCall<GeneralSupportTicket[]>(`/support-tickets${query}`)
  },
  getMine: (id: string) =>
    supportCall<GeneralSupportTicket>(`/support-tickets/${encodeURIComponent(id)}`),
  create: (payload: CreateGeneralSupportTicketPayload, idempotencyKey: string) =>
    supportCall<GeneralSupportTicket>("/support-tickets", "POST", payload, { "Idempotency-Key": idempotencyKey }),
  addDriverMessage: (id: string, message: string) =>
    supportCall<GeneralSupportTicket>(`/support-tickets/${encodeURIComponent(id)}/messages`, "POST", { message }),

  listStaff: (params?: { status?: string; category?: string; siteId?: string }) => {
    const query = new URLSearchParams()
    if (params?.status) query.set("status", params.status)
    if (params?.category) query.set("category", params.category)
    if (params?.siteId) query.set("siteId", params.siteId)
    const qs = query.toString() ? `?${query}` : ""
    return supportCall<GeneralSupportTicket[]>(`/staff/support-tickets${qs}`)
  },
  getStaff: (id: string) =>
    supportCall<GeneralSupportTicket>(`/staff/support-tickets/${encodeURIComponent(id)}`),
  updateStatus: (id: string, status: SupportTicketStatus, resolutionNotes?: string) =>
    supportCall<GeneralSupportTicket>(`/staff/support-tickets/${encodeURIComponent(id)}/status`, "PATCH", {
      status,
      resolutionNotes,
    }),
  addStaffMessage: (id: string, message: string) =>
    supportCall<GeneralSupportTicket>(`/staff/support-tickets/${encodeURIComponent(id)}/messages`, "POST", { message }),
}

export const reportedIssuesApi = {
  listMine: () => supportCall<ReportedIssue[]>("/reported-issues"),
  create: (payload: CreateReportedIssuePayload) =>
    supportCall<ReportedIssue>("/reported-issues", "POST", payload),
  hideMine: (id: string) =>
    supportCall<boolean>(`/reported-issues/${encodeURIComponent(id)}`, "DELETE"),
  listForSite: (siteId: string) => {
    const query = new URLSearchParams({ siteId })
    return supportCall<ReportedIssue[]>(`/staff/reported-issues?${query}`)
  },
  resolve: (id: string, siteId: string) => {
    const query = new URLSearchParams({ siteId })
    return supportCall<ReportedIssue>(
      `/staff/reported-issues/${encodeURIComponent(id)}/resolve?${query}`,
      "PATCH",
    )
  },
}
