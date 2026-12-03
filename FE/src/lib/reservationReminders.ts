import type { OwnReservation } from "./reservationsApi"

type Booking = Pick<OwnReservation, "reservationId" | "state" | "start" | "end" | "siteId" | "siteName" | "siteAddress">

export type ReservationReminder = {
  id: string
  kind: "start" | "end"
  title: string
  siteId: string
  siteName?: string | null
  siteAddress?: string | null
  showAt: number
  until: number
}

const timeFormat = new Intl.DateTimeFormat("en-US", { dateStyle: "medium", timeStyle: "short" })

export function reservationReminderDetails(item: ReservationReminder, resolvedSiteName?: string | null) {
  const time = `${item.kind === "start" ? "Starts" : "Ends"} ${timeFormat.format(item.until)}`
  const location = [item.siteName || resolvedSiteName, item.siteAddress].filter(Boolean).join(" · ")
  return { time, location: location || "Parking location unavailable" }
}

export function reservationReminders(bookings: Booking[]) {
  const reminders = new Map<string, ReservationReminder>()
  for (const booking of bookings) {
    const start = Date.parse(booking.start)
    const end = Date.parse(booking.end)
    if (!Number.isFinite(start) || !Number.isFinite(end) || end <= start) continue
    const upcoming = booking.state === "CONFIRMED" || booking.state === "ALLOCATED"
    function add(kind: ReservationReminder["kind"], title: string, showAt: number, until: number) {
      const id = `${booking.reservationId}:${kind}:${until}`
      reminders.set(id, { id, kind, title, siteId: booking.siteId, siteName: booking.siteName, siteAddress: booking.siteAddress, showAt, until })
    }
    if (upcoming) add("start", "Your parking reservation starts soon", start - 15 * 60_000, start)
    if (upcoming || booking.state === "PARKING") {
      add("end", "Your reserved parking time ends soon", Math.max(start, end - 10 * 60_000), end)
    }
  }
  return [...reminders.values()].sort((a, b) => a.until - b.until)
}

export function currentReservationReminders(reminders: ReservationReminder[], now: number) {
  const visible = reminders.filter((item) => item.showAt <= now && now < item.until)
  const nextChange = Math.min(
    ...reminders.map((item) => now < item.showAt ? item.showAt : now < item.until ? item.until : Infinity),
  )
  return { visible, nextChange }
}
