import { request } from "./authApi"

const notificationServer = (import.meta.env.VITE_NOTIFICATION_API_BASE_URL ?? "http://localhost:5068").replace(/\/$/, "")

export interface BackendNotificationDto {
  id: string
  originatingEvent: string
  recipientId: string
  channel: string
  templateCode: string
  title: string
  message: string
  payload: string
  isRead: boolean
  readAt: string | null
  status: string
  createdAt: string
}

async function call<T>(path: string, method = "GET", body?: unknown): Promise<T> {
  const response = await request<{ success: boolean; data: T }>(path, method, body, "/api/v1/notifications", notificationServer)
  if (!response.success || response.data == null) throw new Error("Notification Service returned no data.")
  return response.data
}

export const notificationsApi = {
  list: (limit = 50) => call<BackendNotificationDto[]>(`?limit=${limit}`),
  markRead: (id: string) => call<unknown>(`/${encodeURIComponent(id)}/read`, "PATCH"),
  markAllRead: () => call<unknown>("/mark-all-read", "POST"),
}
