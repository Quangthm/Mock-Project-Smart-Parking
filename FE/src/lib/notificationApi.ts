import { request } from "./authApi"

type NotificationItem = {
  id: string
  channel: string
  title: string
  message: string
  isRead: boolean
  createdAt: string
}

const baseUrl = (import.meta.env.VITE_NOTIFICATION_API_BASE_URL?.trim() || "http://localhost:5068").replace(/\/+$/, "")

async function notificationRequest<T>(path: string, method: "GET" | "PATCH" | "POST") {
  // NotificationAuditService resolves the recipient from the authenticated JWT.
  const result = await request<{ success: boolean; data: T }>(path, method, undefined, "/api/v1/notifications", baseUrl)
  if (!result?.success || result.data == null) throw new Error("Invalid notification response.")
  return result.data
}

export const notificationApi = {
  async list() {
    const items = await notificationRequest<NotificationItem[]>("?limit=50", "GET")
    if (!Array.isArray(items)) throw new Error("Invalid notification list.")
    return items.filter((item) => item.channel === "IN_APP")
  },
  markRead(id: string) {
    return notificationRequest<NotificationItem>(`/${encodeURIComponent(id)}/read`, "PATCH")
  },
  markAllRead() {
    return notificationRequest<{ markedCount: number }>("/mark-all-read", "POST")
  },
}
