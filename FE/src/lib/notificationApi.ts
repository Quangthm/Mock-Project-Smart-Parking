import { request } from "./authApi"
import { formatVietnamesePlateValue } from "./vehiclesApi"

type NotificationItem = {
  id: string
  channel: string
  title: string
  message: string
  templateCode?: string
  payload?: string
  isRead: boolean
  createdAt: string
}

const baseUrl = (import.meta.env.VITE_NOTIFICATION_API_BASE_URL?.trim() || "http://localhost:5068").replace(/\/+$/, "")
const confirmationTime = new Intl.DateTimeFormat("en-GB", {
  dateStyle: "medium",
  timeStyle: "short",
  timeZone: "Asia/Ho_Chi_Minh",
})
const paymentAmount = new Intl.NumberFormat("en-US")

function readPayload(source: string | undefined): Record<string, unknown> {
  try {
    const data: unknown = source ? JSON.parse(source) : null
    if (data && typeof data === "object" && !Array.isArray(data)) return data as Record<string, unknown>
  } catch {
    // Older or malformed notifications can still be displayed without structured details.
  }
  return {}
}

function displayNotification(item: NotificationItem): NotificationItem {
  if (item.templateCode === "RESERVATION_CONFIRMED") {
    const { reservationId, occurredAt } = readPayload(item.payload)
    const reservation = typeof reservationId === "string" && reservationId ? `Reservation ${reservationId}` : "Your reservation"
    const time = typeof occurredAt === "string" ? Date.parse(occurredAt) : NaN
    const when = Number.isFinite(time) ? ` on ${confirmationTime.format(time)} (Vietnam time)` : ""
    return { ...item, title: "Parking reservation confirmed", message: `${reservation} was confirmed${when}.` }
  }

  if (item.templateCode !== "PAYMENT_SUCCESS") return item
  const { referenceType, amount, currency, paymentMethod, plateNumber } = readPayload(item.payload)
  if (referenceType === "MONTHLY_PASS") {
    const plate = typeof plateNumber === "string" && plateNumber.trim()
      ? ` for vehicle ${formatVietnamesePlateValue(plateNumber, "CAR")}` : ""
    const method = typeof paymentMethod === "string" && paymentMethod
      ? ` via ${paymentMethod === "PAYOS" ? "payOS" : paymentMethod}` : ""
    const value = typeof amount === "number" && Number.isFinite(amount) && typeof currency === "string" && currency
      ? ` of ${paymentAmount.format(amount)} ${currency}` : ""
    return {
      ...item,
      title: "Monthly parking pass payment received",
      message: `We received your payment${value}${method}${plate}. Check My Passes for the latest activation status.`,
    }
  }
  if (referenceType !== "RESERVATION" && item.title !== "Thanh toán đặt cọc thành công") return item

  const plate = typeof plateNumber === "string" && plateNumber ? `License plate: ${plateNumber}. ` : ""
  const method = typeof paymentMethod === "string" && paymentMethod
    ? ` via ${paymentMethod === "PAYOS" ? "payOS" : paymentMethod}` : ""
  const payment = typeof amount === "number" && Number.isFinite(amount) && typeof currency === "string" && currency
    ? `Deposit of ${paymentAmount.format(amount)} ${currency} paid${method}.` : `Deposit paid${method}.`
  return {
    ...item,
    title: "Reservation deposit paid",
    message: `${plate}${payment} Your reservation is being confirmed.`,
  }
}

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
    return items.filter((item) => item.channel === "IN_APP").map(displayNotification)
  },
  markRead(id: string) {
    return notificationRequest<NotificationItem>(`/${encodeURIComponent(id)}/read`, "PATCH")
  },
  markAllRead() {
    return notificationRequest<{ markedCount: number }>("/mark-all-read", "POST")
  },
}
