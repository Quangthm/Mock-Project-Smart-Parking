import { getSessionGeneration } from "./authApi"
import type { PassSubscriptionStatus } from "./passSubscriptionsApi"
import { showUiToast } from "./uiToast"

export interface MonthlyPassReturnReference {
  requestId: string
  siteName: string
}

const announced = new Set<string>()
export const passSubscriptionsChangedEvent = "sp:pass-subscriptions-changed"
const passDate = new Intl.DateTimeFormat("en-GB", {
  dateStyle: "medium",
  timeStyle: "short",
  timeZone: "Asia/Ho_Chi_Minh",
})

function returnKey(accountScope: string, orderId: string) {
  return `sp:monthly-pass-return:${accountScope}:${orderId.toLowerCase()}`
}

export function rememberMonthlyPassReturn(accountScope: string, orderId: string, reference: MonthlyPassReturnReference) {
  try {
    sessionStorage.setItem(returnKey(accountScope, orderId), JSON.stringify(reference))
  } catch {
    // The active purchase dialog can still check status if storage is blocked.
  }
}

export function readMonthlyPassReturn(accountScope: string, orderId: string): MonthlyPassReturnReference | null {
  try {
    const value: MonthlyPassReturnReference | null = JSON.parse(sessionStorage.getItem(returnKey(accountScope, orderId)) ?? "null")
    return value && typeof value.requestId === "string" && typeof value.siteName === "string" ? value : null
  } catch {
    return null
  }
}

export function isMonthlyPassPending(state: PassSubscriptionStatus["state"]) {
  return state === "PENDING_AUTHORIZATION" || state === "PENDING_ORDER" || state === "PENDING_PAYMENT"
}

export function monthlyPassExpiry(expireAt: string | null) {
  const time = Date.parse(expireAt ?? "")
  return Number.isFinite(time) ? `${passDate.format(time)} (Vietnam time)` : null
}

export function announceMonthlyPassActivation(status: PassSubscriptionStatus, siteName: string) {
  if (status.state !== "ACTIVE") return
  const key = `sp:monthly-pass-activation-toast:${status.requestId.toLowerCase()}`
  if (announced.has(key)) return
  try {
    if (sessionStorage.getItem(key)) return
    sessionStorage.setItem(key, "1")
  } catch {
    // In-memory deduplication still covers repeated responses in this page.
  }
  announced.add(key)
  const expiry = monthlyPassExpiry(status.expireAt)
  const details = [siteName, expiry && `Valid until ${expiry}`].filter(Boolean).join(" · ")
  showUiToast("Monthly parking pass activated", details || "Your pass is ready in My Passes.", "success", getSessionGeneration())
}
