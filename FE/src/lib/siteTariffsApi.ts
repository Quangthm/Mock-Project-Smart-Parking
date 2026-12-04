import { ensureAccessToken } from "./authApi"

const paymentBase = (import.meta.env.VITE_PAYMENT_API_BASE_URL ?? "http://localhost:5065").replace(/\/$/, "")

export const tariffVehicleTypes = ["CAR", "MOTORCYCLE", "OVERSIZED"] as const
export type TariffVehicleType = typeof tariffVehicleTypes[number]

export interface TariffTimeBlock {
  blockCode: string
  startTime: string
  endTime: string
  ratePerHourVnd: number
}

export interface TariffRevision {
  revisionId: string
  revisionNumber: number
  effectiveFrom: string
  effectiveTo: string | null
  freeParkingGraceMinutes: number
  timeZoneId: string
  roundingMode: string
  timeBlocks: TariffTimeBlock[]
}

export interface SiteTariff {
  vehicleType: TariffVehicleType
  name: string
  activeRevision: TariffRevision | null
  scheduledRevisions: TariffRevision[]
}

export interface SiteTariffInput {
  name?: string
  freeParkingGraceMinutes: number
  timeZoneId: string
  roundingMode: string
  effectiveFrom: string | null
  timeBlocks: TariffTimeBlock[]
}

const errorMessages: Record<string, string> = {
  FORBIDDEN_SITE_SCOPE: "Your account cannot manage rates for this parking lot.",
  SITE_NOT_FOUND: "This parking lot could not be found.",
  SCHEDULED_REVISION_CONFLICT: "A revision already starts at that time. Choose another activation time.",
  RESOURCE_CONFLICT: "These rates changed while you were saving. Refresh the rates before saving again.",
  INVALID_EFFECTIVE_FROM: "Choose a future activation time.",
  OVERLAPPING_TIME_BLOCKS: "Rate periods must not overlap.",
  UNCOVERED_TIME_BLOCKS: "Rate periods must cover all 24 hours.",
  INVALID_TIMEZONE: "Enter a valid time zone for the rate periods.",
  INVALID_PRICING_POLICY: "Check the rate periods and pricing settings.",
  UNSUPPORTED_VEHICLE_TYPE: "This vehicle type is not supported.",
}

export class TariffSaveNeedsRefresh extends Error {}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const token = await ensureAccessToken()
  init.signal?.throwIfAborted()
  if (!token) throw new Error("Sign in again to manage parking rates.")

  let response: Response
  try {
    response = await fetch(`${paymentBase}/api/v1/pricing/lots/${path}`, {
      ...init,
      cache: "no-store",
      headers: { Accept: "application/json", Authorization: `Bearer ${token}`, ...init.headers },
    })
  } catch (error) {
    if (init.signal?.aborted) throw error
    if (init.method === "PUT") {
      throw new TariffSaveNeedsRefresh("The save result could not be verified. Refresh the rates before trying again.")
    }
    throw new Error("Payment Service could not be reached. Try again.")
  }
  const payload = await response.json().catch(() => null) as
    { success?: boolean; data?: T; code?: string; traceId?: string } | null
  if (response.ok && payload?.success && payload.data != null) return payload.data

  if (init.method === "PUT" && (response.ok || response.status >= 500)) {
    throw new TariffSaveNeedsRefresh("The save result could not be verified. Refresh the rates before trying again.")
  }
  const message = (payload?.code ? errorMessages[payload.code] : undefined) ?? ({
    400: "Check the tariff form and try again.",
    401: "Your session has expired. Sign in again to manage parking rates.",
    403: "Your account cannot manage rates for this parking lot.",
    404: "The parking lot or tariff endpoint could not be found.",
    409: "These rates changed while you were saving. Refresh the rates before saving again.",
  } as Record<number, string>)[response.status] ?? "Payment Service could not complete this tariff request."
  if (init.method === "PUT" && response.status === 409 && payload?.code !== "SCHEDULED_REVISION_CONFLICT") {
    throw new TariffSaveNeedsRefresh(message)
  }
  throw new Error(message)
}

const tariffPath = (siteId: string) => `${encodeURIComponent(siteId)}/tariffs`

export const siteTariffsApi = {
  list: (siteId: string, signal?: AbortSignal) =>
    request<{ tariffs: SiteTariff[] }>(tariffPath(siteId), { signal }),
  save: (siteId: string, vehicleType: TariffVehicleType, input: SiteTariffInput) =>
    request<{ isScheduled: boolean; revision: TariffRevision }>(`${tariffPath(siteId)}/${vehicleType}`, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(input),
    }),
  history: (siteId: string, vehicleType: TariffVehicleType, signal?: AbortSignal) =>
    request<TariffRevision[]>(`${tariffPath(siteId)}/${vehicleType}/revisions`, { signal }),
}
