import { getSessionGeneration } from "./authApi"
import { parkingApi } from "./parkingApi"
import { reservationsApi } from "./reservationsApi"
import { showUiToast } from "./uiToast"

const pending = new Set<string>()
const confirmedTime = new Intl.DateTimeFormat("en-US", { dateStyle: "medium", timeStyle: "short" })

export async function announceReservationConfirmation(reservationId: string) {
  const id = reservationId.toLowerCase()
  const key = `sp:reservation-confirmation-toast:${id}`
  if (pending.has(id) || sessionStorage.getItem(key)) return
  const generation = getSessionGeneration()
  pending.add(id)
  try {
    let message = "Your booking is ready. View it in Current Booking."
    try {
      const booking = await reservationsApi.booking(reservationId)
      if (booking.reservationId.toLowerCase() !== id || generation !== getSessionGeneration()) return
      const siteName = booking.siteName || await parkingApi.operationalLayout(booking.siteId)
        .then((layout) => layout.siteId === booking.siteId ? layout.siteName : null).catch(() => null)
      const start = Date.parse(booking.start)
      const end = Date.parse(booking.end)
      if (Number.isFinite(start) && Number.isFinite(end) && end > start) {
        const location = [siteName, booking.siteAddress].filter(Boolean).join(" · ")
        message = `${confirmedTime.format(start)} – ${confirmedTime.format(end)} · ${location || "Parking location unavailable"}`
      }
    } catch {
      // A detail read failure does not change the already confirmed reservation.
    }
    if (generation !== getSessionGeneration() || sessionStorage.getItem(key)) return
    sessionStorage.setItem(key, "1")
    showUiToast("Your parking reservation is confirmed", message, "success", generation)
  } finally {
    pending.delete(id)
  }
}
