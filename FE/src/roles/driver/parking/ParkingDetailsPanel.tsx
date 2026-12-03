import { useState } from "react"
import type { DrivingRoute } from "../../../lib/routingApi"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { LotPolicyModal } from "../../../components/modals/LotPolicyModal"
import { buildExternalDirectionsUrl, discoveryAvailabilityLabel, discoveryPriceLabel, type DiscoveryLotItem } from "../../../lib/driverDiscoveryApi"
import { PassOffersDialog } from "../subcriptions/PassOffers"
import { driverData as store } from "../data/data"

type RouteStatus = "idle" | "locating" | "loading" | "ready" | "error"

export function ParkingDetailsPanel({ lot, guest, canBook, route, routeStatus, routeError, coordinateError, onDirection, onCloseRoute, onBook, onClose }: {
  lot: DiscoveryLotItem
  guest: boolean
  canBook: boolean
  route: DrivingRoute | null
  routeStatus: RouteStatus
  routeError: string
  coordinateError: string
  onDirection: () => void
  onCloseRoute: () => void
  onBook: () => void
  onClose: () => void
}) {
  const [policyOpen, setPolicyOpen] = useState(false)
  const [passOffersOpen, setPassOffersOpen] = useState(false)
  const closed = lot.availability.reason === "closed"
  const count = lot.fieldStatus.availability.freshness === "stale" ? null : lot.availability.availableCount
  const status = count === null ? "is-unknown" : closed || count === 0 ? "is-full" : "is-available"
  const observation = lot.availability.asOf
  const savedLot = !guest && policyOpen ? store.getLots().find(item => item.id === lot.siteId) : undefined

  return (
    <aside className="find-parking-details-panel" aria-label="Parking details">
      <div className="find-parking-details-header">
        <div className="find-parking-details-heading">
          <div className="find-parking-details-title-row">
            <h2>{lot.name}</h2>
            {!guest && <button type="button" className="find-parking-policy-button" onClick={() => setPolicyOpen(true)}>
              <UntitledIcon name="file" size={14} /> Policy
            </button>}
          </div>
        </div>
        <button type="button" className="find-parking-icon-button" onClick={onClose} aria-label="Close parking details"><UntitledIcon name="x" size={18} /></button>
      </div>
      <div className="find-parking-details-scroll">
        <p className="find-parking-details-address"><UntitledIcon name="map-pin" size={16} />{lot.address}</p>
        <span className={"find-parking-status " + status}>{discoveryAvailabilityLabel(lot)}</span>
        <div className="find-parking-details-section">
          <dl className="find-parking-details-list">
            <div><dt>Parking rate</dt><dd>{discoveryPriceLabel(lot)}</dd></div>
            <div><dt>Straight-line distance</dt><dd>{(lot.distanceMeters / 1000).toFixed(1)} km</dd></div>
            {observation && <div><dt>Availability checked</dt><dd>{new Date(observation).toLocaleString()}</dd></div>}
          </dl>
        </div>
        {coordinateError && <p className="find-parking-feedback is-error" role="alert">{coordinateError}</p>}
        {routeStatus !== "idle" && <div className="find-parking-directions" role="status" aria-live="polite">
          {routeStatus === "locating" && "Finding your location…"}
          {routeStatus === "loading" && "Calculating driving route…"}
          {routeStatus === "error" && <span className="find-parking-route-error">{routeError} <button type="button" onClick={onDirection}>Retry</button></span>}
          {routeStatus === "ready" && route && <span>Driving route · {route.distanceKm.toFixed(1)} km · about {Math.round(route.durationMinutes)} min</span>}
        </div>}
      </div>
      <div className="find-parking-details-actions">
        {!guest && <button type="button" className="btn-outline" onClick={routeStatus === "idle" ? onDirection : onCloseRoute} disabled={!!coordinateError}>
          <UntitledIcon name="map-pin" size={16} />{routeStatus === "idle" ? "Direction" : "Close directions"}
        </button>}
        <button type="button" className={guest ? "btn-primary col-span-2" : "btn-primary"} onClick={onBook} disabled={!canBook || closed}>{guest ? "Sign in to book" : "Book Now"}</button>
        {!guest && <>
          <button type="button" className="btn-outline col-span-2" aria-haspopup="dialog" onClick={() => setPassOffersOpen(true)}>
            <UntitledIcon name="ticket" size={16} />View parking passes
          </button>
          <a className="btn-outline col-span-2" href={buildExternalDirectionsUrl(lot.latitude, lot.longitude)} target="_blank" rel="noreferrer">
            <UntitledIcon name="map" size={16} />Open in Google Maps
          </a>
        </>}
      </div>
      {policyOpen && <LotPolicyModal lot={savedLot} onClose={() => setPolicyOpen(false)} />}
      {passOffersOpen && <PassOffersDialog siteId={lot.siteId} name={lot.name} address={lot.address} onClose={() => setPassOffersOpen(false)} />}
    </aside>
  )
}
