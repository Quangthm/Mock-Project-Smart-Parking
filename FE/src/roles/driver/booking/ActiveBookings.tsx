import { useEffect, useState, useSyncExternalStore } from "react"
import { getSessionGeneration, subscribeAuthSession } from "../../../lib/authApi"
import { driverReservationApi, type DriverReservation } from "../../../lib/driverReservationApi"
import { formatStatus } from "../../../lib/formatStatus"
import { readReservationAttempt } from "./ReservationCheckout"

import { useApp } from "../../../context/AppContext"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { Badge, type BadgeTone } from "../../../components/ui/Badge"
import { driverData as store } from "../data/data"
import { LiveReservations } from "./LiveReservations"
import "../../../booking-support.css"
import "./recent-reservations.css"

const reservationDate = new Intl.DateTimeFormat("en-US", { month: "short", day: "numeric", year: "numeric" })
const reservationTime = new Intl.DateTimeFormat("en-US", { hour: "numeric", minute: "2-digit" })
function reservationStamp(value: string, formatter: Intl.DateTimeFormat) {
  return Number.isFinite(Date.parse(value)) ? formatter.format(new Date(value)) : "Unavailable"
}
const reservationTone: Record<string, BadgeTone> = {
  COMPLETED: "success", PENDING_PAYMENT: "warning", NO_SHOW: "danger", UNFULFILLABLE: "danger", INVALIDATED: "danger",
  CONFIRMED: "primary", ALLOCATED: "primary", PARKING: "primary",
}

export function ActiveBookings({ onResumeReservation }: { onResumeReservation?: (siteId: string) => void } = {}) {
  const { user } = useApp()
  const generation = useSyncExternalStore(subscribeAuthSession, getSessionGeneration)
  if (!user) return null
  const scope = user.id + ":" + generation
  return <LiveReservations key={scope} accountScope={scope}>
    <ServerReservations userId={user.id} onResume={onResumeReservation} />
  </LiveReservations>
}

function ServerReservations({ userId, onResume }: { userId: string; onResume?: (siteId: string) => void }) {
  const [result, setResult] = useState<DriverReservation[] | null>(null)
  const [error, setError] = useState("")
  const [retry, setRetry] = useState(0)

  async function load(isCurrent: () => boolean) {
    try {
      const reservations = await driverReservationApi.list()
      if (isCurrent()) { setResult(reservations); setError("") }
    } catch (cause) {
      if (isCurrent()) setError(cause instanceof Error ? cause.message : "Could not load reservations.")
    }
  }

  useEffect(() => {
    let current = true
    const read = () => { void load(() => current) }
    const restore = (event: PageTransitionEvent) => { if (event.persisted) read() }
    read()
    window.addEventListener("pageshow", restore)
    window.addEventListener("sp-data-change", read)
    return () => {
      current = false
      window.removeEventListener("pageshow", restore)
      window.removeEventListener("sp-data-change", read)
    }
  }, [userId, retry])

  return <details className="card driver-recent-reservations">
    <summary className="recent-reservations-header">
      <div><div className="recent-reservations-title"><h2>Recent reservations</h2>
        {result && !error && <span className="recent-reservations-count" aria-label={`${result.length} reservations`}>{result.length}</span>}
      </div><p>Your latest bookings, at a glance.</p></div>
      <span className="recent-reservations-toggle" aria-hidden="true"><UntitledIcon name="chevron-down" size={20} /></span>
    </summary>
    {error && <div className="recent-reservations-message"><p role="alert">{error}</p>
      <button type="button" className="btn-outline" onClick={() => setRetry(value => value + 1)}>Retry</button>
    </div>}
    {!error && !result && <p className="recent-reservations-message" role="status">Loading reservations…</p>}
    {result?.length === 0 && !error && <p className="recent-reservations-message">No reservations yet. Your next booking will appear here.</p>}
    {result && result.length > 0 && <ul className="recent-reservations-list">
      {result.map(item => {
        const site = store.getLots().find(lot => lot.id === item.siteId)
        const attempt = readReservationAttempt(`sp_reservation_attempt:${userId}:${item.siteId}`)
        return <li key={item.reservationId} className="recent-reservation-row">
          <div className="recent-reservation-site">
            <span className="recent-reservation-mark" aria-hidden="true"><UntitledIcon name="parking" size={22} /></span>
            <div><strong>{site?.name || "Parking reservation"}</strong><span className="recent-reservation-date"><UntitledIcon name="calendar" size={14} />{reservationStamp(item.start, reservationDate)}</span></div>
          </div>
          <dl className="recent-reservation-schedule">
            <div><dt>Starts</dt><dd><time dateTime={item.start}>{reservationStamp(item.start, reservationTime)}</time></dd></div>
            <div><dt>Ends</dt><dd><time dateTime={item.end}>{reservationStamp(item.end, reservationTime)}</time>{reservationStamp(item.start, reservationDate) !== reservationStamp(item.end, reservationDate) && <small>{reservationStamp(item.end, reservationDate)}</small>}</dd></div>
          </dl>
          <div className="recent-reservation-outcome"><Badge tone={reservationTone[item.state] || "muted"} className="recent-reservation-status"><span aria-hidden="true" />{formatStatus(item.state)}</Badge>
            {onResume && site && attempt?.reservationId === item.reservationId && item.state === "PENDING_PAYMENT" && <button type="button" className="btn-outline" onClick={() => onResume(site.id)}>Resume reservation<UntitledIcon name="arrow-right" size={16} /></button>}
          </div>
        </li>
      })}
    </ul>}
  </details>
}
