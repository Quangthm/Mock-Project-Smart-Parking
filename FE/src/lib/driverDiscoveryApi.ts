import { request } from "./authApi"
import { reservationServer } from "./reservationsApi"

export type DiscoveryVehicleType = "CAR" | "MOTORCYCLE"
export type DiscoveryLotType = "outdoor" | "basement" | "multi_storey"
export type DiscoverySort = "distance" | "price" | "availability"

export interface DiscoverySearchParams {
  lat: number
  lon: number
  vehicleType: DiscoveryVehicleType
  radiusKm?: number
  lotType?: DiscoveryLotType
  availableOnly?: boolean
  startAt?: string
  endAt?: string
  timeZone?: "Asia/Ho_Chi_Minh"
  minTotalVnd?: number
  maxTotalVnd?: number
  keyword?: string
  sort?: DiscoverySort
  limit?: number
  cursor?: string
}

type FieldStatus = { freshness: "fresh" | "unknown" | "stale"; reason: string | null }

export interface DiscoveryLotItem {
  siteId: string
  name: string
  address: string
  latitude: number
  longitude: number
  lotType: DiscoveryLotType
  supportedVehicleTypes: DiscoveryVehicleType[]
  distanceMeters: number
  availability: { kind: "current" | "interval"; availableCount: number | null; asOf: string | null; reason: string | null }
  price: { kind: "tariff" | "estimate"; amountVnd: number; billingUnit: "hour" | "total"; policyVersion: number; asOf: string } | null
  sourceAsOf: { facility: string; operations: string | null; payment: string | null }
  fieldStatus: { facility: FieldStatus; availability: FieldStatus; price: FieldStatus }
}
export interface DiscoveryResponse { items: DiscoveryLotItem[]; nextCursor: string | null; asOf: string }
type HistoricalLocation = { siteId: string; siteName: string; latitude: number; longitude: number }

export function buildDiscoveryQuery(params: DiscoverySearchParams): string {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== "") query.set(key, String(value))
  }
  return query.toString()
}

export class DiscoveryError extends Error {
  constructor(readonly code: string, readonly status: number) {
    super(code)
  }
}

export async function searchDiscoveryLots(params: DiscoverySearchParams, signal?: AbortSignal): Promise<DiscoveryResponse> {
  const timeout = AbortSignal.timeout(10_000)
  const response = await fetch(reservationServer + "/api/parking-search?" + buildDiscoveryQuery(params), {
    cache: "no-store",
    credentials: "omit",
    signal: signal ? AbortSignal.any([signal, timeout]) : timeout,
  }).catch(error => {
    if (timeout.aborted && !signal?.aborted) throw new DiscoveryError("DEPENDENCY_TIMEOUT", 504)
    throw error
  })
  const result = await response.json().catch(() => null)
  if (!response.ok || !result?.success || !Array.isArray(result.data?.items)) {
    throw new DiscoveryError(result?.code ?? "DEPENDENCY_UNAVAILABLE", response.status)
  }
  return result.data
}

export async function getLastBookedLocation(signal: AbortSignal): Promise<HistoricalLocation | null> {
  const result = await request<{ success: boolean; data: HistoricalLocation | null }>(
    "/me/discovery/last-booked-location", "GET", undefined, "/api", reservationServer, undefined, { signal },
  )
  if (!result.success) throw new Error("Could not load your previous booking location.")
  return result.data
}

export function discoveryAvailabilityLabel(lot: DiscoveryLotItem) {
  if (lot.availability.reason === "closed") return "Closed"
  if (lot.fieldStatus.availability.freshness === "stale") return "Availability out of date"
  const count = lot.availability.availableCount
  if (count === null) return "Availability unknown"
  return count === 0 ? "No spaces available" : count + (count === 1 ? " space available" : " spaces available")
}

export function discoveryPriceLabel(lot: DiscoveryLotItem) {
  if (lot.fieldStatus.price.freshness === "stale") return "Price out of date"
  if (!lot.price) return "Price unavailable"
  return lot.price.amountVnd.toLocaleString("en-US") + " VND " + (lot.price.billingUnit === "hour" ? "/ hour" : "estimated total")
}

export function buildExternalDirectionsUrl(latitude: number, longitude: number): string {
  return "https://www.google.com/maps/dir/?api=1&destination=" + latitude + "," + longitude
}
