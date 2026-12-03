import { parkingApi } from "../../../lib/parkingApi"
import { mapOperationalLayoutSlot } from "../../../lib/driverSlotMapping"
import type { DiscoveryLotType } from "../../../lib/driverDiscoveryApi"
import type { ParkingLot } from "../../../lib/types"

export type BookingEntryIntent = {
  siteId: string
  vehicleType: "CAR"
  lotType?: DiscoveryLotType
  vehicleId?: string
  startAt?: string
  endAt?: string
}

export type GuestBookingIntent = BookingEntryIntent & { expiresAt: number }

export type BookingSite = Pick<ParkingLot, "id" | "name" | "slots" | "floors"> &
  Partial<Pick<ParkingLot, "address" | "type" | "modelUrl">>

const uuid = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i
const offsetTime = /(?:Z|[+-]\d{2}:\d{2})$/

export function validBookingTimes(startAt?: string, endAt?: string) {
  if (!startAt || !endAt || !offsetTime.test(startAt) || !offsetTime.test(endAt)) return null
  const start = Date.parse(startAt)
  const end = Date.parse(endAt)
  if (!(start > Date.now() && end > start)) return null
  return { startAt, endAt }
}

export function bookingLocalTime(value?: string) {
  if (!value) return ""
  const time = new Date(value)
  if (!Number.isFinite(time.getTime())) return ""
  return new Date(time.getTime() - time.getTimezoneOffset() * 60_000).toISOString().slice(0, 16)
}

export async function resolveBookingSite(intent: BookingEntryIntent): Promise<BookingSite> {
  if (intent.vehicleType !== "CAR" || !uuid.test(intent.siteId)) throw new Error("Select a valid parking site for a car reservation.")
  const layout = await parkingApi.operationalLayout(intent.siteId, { vehicleType: "CAR" })
  if (layout.siteId.toLowerCase() !== intent.siteId.toLowerCase() || !layout.siteName?.trim() || !Array.isArray(layout.slots)) {
    throw new Error("This parking site could not be verified. Choose a site again in Search Parking.")
  }
  const slots = layout.slots
    .filter(slot => slot.supportedVehicleType === "CAR" && uuid.test(slot.slotId))
    .map(slot => {
      const mapped = mapOperationalLayoutSlot(slot)
      if (mapped.status === "available" && (!layout.isFresh || !slot.isBookable)) mapped.status = "disabled"
      return mapped
    })
  if (!slots.length) throw new Error("This site has no registered car spaces available for selection.")
  return {
    id: layout.siteId,
    name: layout.siteName,
    type: intent.lotType === "multi_storey" ? "multi-storey"
      : intent.lotType === "outdoor" || intent.lotType === "basement" ? intent.lotType : undefined,
    slots,
    floors: Math.max(...slots.map(slot => slot.floor)),
  }
}
