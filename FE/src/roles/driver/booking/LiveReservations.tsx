import { useCallback, useEffect, useRef, useState, type ReactNode } from "react"
import { getSessionGeneration } from "../../../lib/authApi"
import { reservationsApi, type OwnReservation } from "../../../lib/reservationsApi"
import { formatStatus } from "../../../lib/formatStatus"
import { announceReservationConfirmation } from "../../../lib/reservationConfirmationToast"
import { useReservationProgress } from "../../../lib/reservationProgress"
import { getCurrentVehicleLocation, type VehicleLocationData } from "../../../lib/driverVehicleLocationApi"
import { useServerRefresh } from "../../../lib/serverRefresh"
import { FindMyCarCard } from "../parking/FindMyCarCard"
import { PageHeader } from "../../../components/ui/PageHeader"
import { driverData as store } from "../data/data"
import { PaymentCheckout } from "../payments/PaymentCheckout"

export function LiveReservations({ accountScope, children }: { accountScope: string; children?: ReactNode }) {
  const [items, setItems] = useState<OwnReservation[]>([])
  const [error, setError] = useState("")
  const [loading, setLoading] = useState(true)
  const [location, setLocation] = useState<VehicleLocationData | null>(null)
  const [locationError, setLocationError] = useState("")
  const [locationLoading, setLocationLoading] = useState(true)
  const scope = useRef({ mounted: false, generation: getSessionGeneration(), bookingsPending: false, locationPending: false })

  const refreshBookings = useCallback(async () => {
    const session = scope.current
    const current = () => session.mounted && session.generation === getSessionGeneration()
    if (!current() || session.bookingsPending) return
    session.bookingsPending = true
    setLoading(true)
    setError("")
    try {
      const result = await reservationsApi.list()
      if (current()) setItems(result)
    } catch (failure) {
      if (current()) {
        setItems([])
        setError(failure instanceof Error ? failure.message : "Could not load reservations.")
      }
    } finally {
      session.bookingsPending = false
      if (current()) setLoading(false)
    }
  }, [])

  const refreshLocation = useCallback(async () => {
    const session = scope.current
    const current = () => session.mounted && session.generation === getSessionGeneration()
    if (!current() || session.locationPending) return
    session.locationPending = true
    setLocationLoading(true)
    setLocationError("")
    try {
      const result = await getCurrentVehicleLocation()
      if (current()) setLocation(result)
    } catch {
      if (current()) {
        setLocation(null)
        setLocationError("Could not load the current parking session.")
      }
    } finally {
      session.locationPending = false
      if (current()) setLocationLoading(false)
    }
  }, [])

  const refresh = useCallback(async () => {
    await Promise.all([refreshBookings(), refreshLocation()])
  }, [refreshBookings, refreshLocation])
  useServerRefresh(accountScope, refresh)

  useEffect(() => {
    const session = scope.current
    session.mounted = true
    void refresh()
    const reloadBookings = () => { void refreshBookings() }
    const restore = (event: PageTransitionEvent) => { if (event.persisted) void refresh() }
    window.addEventListener("sp-data-change", reloadBookings)
    window.addEventListener("pageshow", restore)
    return () => {
      session.mounted = false
      window.removeEventListener("sp-data-change", reloadBookings)
      window.removeEventListener("pageshow", restore)
    }
  }, [refresh, refreshBookings])

  const upcoming = items.filter(item => ["PENDING_PAYMENT", "CONFIRMED", "ALLOCATED"].includes(item.state))
    .sort((a, b) => a.start.localeCompare(b.start))
  const parked = items.filter(item => item.state === "PARKING")
  const linkedReservation = parked.find(item => location && item.parkingSessionId === location.sessionId)
  // The active-session endpoint also covers check-ins without a reservation.
  const unlistedSession = location && !linkedReservation ? location : null
  const parkingCount = parked.length + Number(Boolean(unlistedSession))
  const parkingLoading = loading || locationLoading

  return <>
    <PageHeader title="Bookings" variant="compact" actions={
      <button type="button" className="btn-outline" disabled={parkingLoading} onClick={() => void refresh()}>Refresh</button>
    } />
    <div className="current-bookings driver-current-bookings">
      {children}
      <FindMyCarCard data={location} loading={locationLoading} error={locationError} reload={() => void refreshLocation()} />
      <section className="driver-booking-group" aria-label="Parking now" aria-busy={parkingLoading}>
        <header className="driver-booking-group-header">
          <div><h2>Parking now</h2><p>Vehicles currently checked in</p></div>
          <div className="driver-booking-group-count"><strong>{parkingCount || (parkingLoading || locationError || error ? "—" : 0)}</strong><span>parked</span></div>
        </header>
        {locationError && <p role="alert">{locationError}</p>}
        {error && <p role="alert">Could not load checked-in reservations.</p>}
        {parkingLoading && !parkingCount && <p role="status">Checking for active parking sessions…</p>}
        {!parkingLoading && !parkingCount && !locationError && !error && <p className="driver-booking-empty">No active parking sessions.</p>}
        <div className="driver-booking-list">
          {parked.map((item) => <ParkedReservation key={item.reservationId} item={item}
            location={item === linkedReservation ? location : null} />)}
          {unlistedSession && <ParkedReservation key={unlistedSession.sessionId} location={unlistedSession} />}
        </div>
      </section>
      <section className="driver-booking-group" aria-label="Upcoming reservations" aria-busy={loading}>
        <header className="driver-booking-group-header"><div><h2>Upcoming bookings</h2><p>Reservations and confirmation from SmartParking</p></div><span>{loading || error ? "—" : upcoming.length}</span></header>
        {error && <p role="alert">{error}</p>}
        {loading ? <p role="status">Loading reservations…</p> : !upcoming.length && !error ? <div className="driver-booking-empty">Your next booking will appear here.</div> : null}
        <div className="driver-booking-list">{upcoming.map(item =>
          <UpcomingReservation key={item.reservationId} booking={item} />
        )}</div>
      </section>
    </div>
  </>
}

function ParkedReservation({ item, location }: { item?: OwnReservation; location: VehicleLocationData | null }) {
  const siteId = item?.siteId ?? location?.siteId
  const lot = store.getLots().find((entry) => entry.id === siteId)
  const slot = lot?.slots.find((entry) => entry.id === (location?.recordedLocation.slotId ?? item?.allocatedSlotId))
  const space = location?.recordedLocation.slotCode ?? slot?.number ?? location?.recordedLocation.zoneCode
  const name = item?.siteName || lot?.name || (location?.siteCode !== siteId && location?.siteCode) || "Parking site"
  return <article className="driver-booking-row">
    <div className="driver-booking-cell"><span className="driver-booking-cell-label">Parking site</span>
      <h3>{name}</h3>
      {(item?.siteAddress || lot?.address) && <p>{item?.siteAddress || lot?.address}</p>}
    </div>
    <div className="driver-booking-cell"><span className="driver-booking-cell-label">Vehicle</span>
      <strong>{item?.licensePlate || "Checked-in vehicle"}</strong>
    </div>
    <div className="driver-booking-cell"><span className="driver-booking-cell-label">Parking space</span>
      <strong>{space ?? "Location unavailable"}</strong>
    </div>
    <div className="driver-booking-cell"><span className="driver-booking-cell-label">Status</span>
      <span className="driver-booking-status is-parking"><span aria-hidden="true" />Checked in</span>
    </div>
  </article>
}

function UpcomingReservation({ booking }: { booking: OwnReservation }) {
  const [paying, setPaying] = useState(false)
  const { snapshot, checkout, connected, reconnect } = useReservationProgress(
    booking.state === "PENDING_PAYMENT" ? booking.requestId : undefined, true,
  )
  const item = snapshot?.reservationId === booking.reservationId ? {
    ...booking, state: snapshot.reservationState ?? booking.state, orderId: snapshot.orderId,
    holdExpiresAt: snapshot.holdExpiresAt,
  } : booking
  const confirmedReservationId = booking.state === "PENDING_PAYMENT" && item.state === "CONFIRMED" ? item.reservationId : null
  useEffect(() => {
    if (confirmedReservationId) void announceReservationConfirmation(confirmedReservationId)
  }, [confirmedReservationId])
  const [now, setNow] = useState(Date.now)
  useEffect(() => {
    if (!item.holdExpiresAt) return
    const timer = window.setTimeout(() => setNow(Date.now()), Math.max(0, Date.parse(item.holdExpiresAt) - Date.now()))
    return () => window.clearTimeout(timer)
  }, [item.holdExpiresAt])
  const payable = checkout && checkout !== "UNAVAILABLE" && checkout.state === "PAYABLE" && checkout.holdExpiresAt &&
    Date.parse(checkout.holdExpiresAt) === Date.parse(item.holdExpiresAt ?? "") &&
    item.holdExpiresAt && Date.parse(item.holdExpiresAt) > now ? checkout.orderId : null
  const paidOrder = checkout && checkout !== "UNAVAILABLE" && checkout.state === "PAID" ? checkout.orderId : null
  const displayOrder = paidOrder ?? (item.state === "PENDING_PAYMENT" && connected ? payable : null)
  const lot = store.getLots().find(lot => lot.id === item.siteId)
  const spaceId = item.allocatedSlotId ?? item.requestedSlotId
  const slot = lot?.slots.find(slot => slot.id === spaceId)
  return <article className="card" style={{ display: "grid", gap: 16 }}>
    <div className="driver-booking-row">
      <div className="driver-booking-cell"><span className="driver-booking-cell-label">Parking site</span><h3>{item.siteName ?? lot?.name ?? "Parking site"}</h3><p>{item.siteAddress ?? lot?.address ?? item.siteId}</p></div>
      <div className="driver-booking-cell"><span className="driver-booking-cell-label">{item.allocatedSlotId ? "Allocated space" : "Requested space"}</span><strong>{slot?.number ?? spaceId ?? "Not assigned"}</strong></div>
      <div className="driver-booking-cell"><span className="driver-booking-cell-label">Parking time</span><strong>{new Date(item.start).toLocaleString()}</strong><span>Until {new Date(item.end).toLocaleString()}</span></div>
      <div className="driver-booking-cell"><span className="driver-booking-status">{formatStatus(item.state)}</span><strong>{item.bookedAmount == null ? "Price unavailable" : `${item.bookedAmount.toLocaleString("vi-VN")} VND`}</strong></div>
    </div>
    {item.state === "PENDING_PAYMENT" && <>
      {!paidOrder && item.holdExpiresAt && <p>Payment deadline: {new Date(item.holdExpiresAt).toLocaleString()}</p>}
      {paidOrder ? (!paying && <p role="status">Payment received</p>) : !connected || checkout === "UNAVAILABLE" ? <button type="button" className="btn-outline" onClick={reconnect}>Reconnect for payment updates</button> : payable ?
        <button type="button" className="btn-outline" aria-expanded={paying} onClick={() => setPaying(value => !value)}>{paying ? "Hide payment" : "View payment"}</button>
      : <p role="status">{checkout?.state === "CLOSED" || checkout?.state === "FAILED" ? formatStatus(checkout.state) : "Preparing secure payment…"} </p>}
    </>}
    {paying && displayOrder && <PaymentCheckout key={displayOrder} showMethodPicker={false} reservationOrderId={displayOrder}
      paymentConfirmed={Boolean(paidOrder)} reservationRequestId={item.requestId ?? undefined} holdExpiresAt={item.holdExpiresAt} />}
  </article>
}
