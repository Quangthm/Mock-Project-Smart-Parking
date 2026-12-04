import { useState, useMemo, useEffect } from "react"
import "../../../booking-support.css"


import { useApp } from "../../../context/AppContext"

import type {
  ParkingLot,
  User,
} from "../../../lib/types"

import { driverData as store } from "../data/data"


import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { PageHeader } from "../../../components/ui/PageHeader"

import { distanceKm, validCoordinates, type LatLng } from "../../../lib/parkingCoordinates"
import { getSessionGeneration } from "../../../lib/authApi"
import { useServerRefresh } from "../../../lib/serverRefresh"
import { resolvePassServiceSiteId } from "../../../lib/passPlansApi"
import { passSubscriptionsApi, type PassSubscriptionSummary } from "../../../lib/passSubscriptionsApi"
import { formatVietnamesePlateValue } from "../../../lib/vehiclesApi"

import { PassOffersDialog } from "./PassOffers"
import { passSubscriptionsChangedEvent } from "../../../lib/monthlyPassConfirmation"
import { ReservationInvoice } from "../history/ReservationInvoice"

function getLotEnterprise(lot: ParkingLot, users: User[]): string {
  const owner = users.find((u) => u.id === lot.ownerId)

  if (owner?.name && !owner.name.includes("demo")) return owner.name

  return "Parking operator"
}

type TabMode = "store" | "my-passes" | "orders"
const passesPerPage = 12
const nearbyRadiusKm = 3
const orderStatusLabels: Record<PassSubscriptionSummary["state"], string> = {
  ACTIVE: "Active",
  PENDING_AUTHORIZATION: "Verifying account",
  PENDING_ORDER: "Preparing payment",
  PENDING_PAYMENT: "Awaiting payment",
  EXPIRED: "Expired",
  REFUND_REQUESTED: "Refund requested",
  DENIED: "Denied",
  FAILED_DEPENDENCY: "Unable to complete",
}

export function Subscriptions() {
  const { user } = useApp()

  const [tabMode, setTabMode] = useState<TabMode>("store")
  const [passPage, setPassPage] = useState(1)
  const [storePage, setStorePage] = useState(1)

  const [searchQuery, setSearchQuery] = useState("")

  const [filterTag, setFilterTag] =
    useState<"all" | "near">("all")
  const [location, setLocation] = useState<LatLng | null>(null)
  const [locationError, setLocationError] = useState("")
  const [locationRetry, setLocationRetry] = useState(0)
  const [passData, setPassData] = useState<{ ownerId: string; items: PassSubscriptionSummary[] } | null>(null)
  const [passLoading, setPassLoading] = useState(false)
  const [passError, setPassError] = useState("")
  const [passRetry, setPassRetry] = useState(0)

  const [selectedLotForDetail, setSelectedLotForDetail] =
    useState<ParkingLot | null>(null)

  const users = useMemo(() => store.getUsers?.() ?? [], [])

  const lots = useMemo(
    () => store.getLots().filter((lot) => lot.status === "active"),
    [],
  )

  const subscriptions = passData?.ownerId === user?.id ? passData?.items : undefined
  const passes = subscriptions?.filter(item => item.state === "ACTIVE") ?? []
  // Legacy entitlements can be active without an associated purchase snapshot.
  const orders = subscriptions?.filter(item => item.planId && item.amount != null) ?? []
  const passPageCount = Math.max(1, Math.ceil(passes.length / passesPerPage))
  const currentPassPage = Math.min(passPage, passPageCount)
  const visiblePasses = passes.slice((currentPassPage - 1) * passesPerPage, currentPassPage * passesPerPage)

  useServerRefresh(user?.id, () => setPassRetry(value => value + 1))

  useEffect(() => {
    const refresh = () => setPassRetry(value => value + 1)
    window.addEventListener(passSubscriptionsChangedEvent, refresh)
    return () => window.removeEventListener(passSubscriptionsChangedEvent, refresh)
  }, [])

  useEffect(() => {
    const ownerId = user?.id
    if (!ownerId) {
      setPassData(null)
      setPassError("")
      setPassLoading(false)
      return
    }

    let active = true
    const generation = getSessionGeneration()
    const current = () => active && generation === getSessionGeneration()
    setPassLoading(true)
    setPassError("")
    void passSubscriptionsApi.mine()
      .then(items => {
        if (!current()) return
        setPassData({ ownerId, items })
      })
      .catch(failure => {
        if (current()) setPassError(failure instanceof Error ? failure.message : "Could not load your passes and orders.")
      })
      .finally(() => { if (current()) setPassLoading(false) })
    return () => { active = false }
  }, [tabMode, user?.id, passRetry])

  useEffect(() => setPassPage(1), [user?.id])

  useEffect(() => {
    if (tabMode !== "store" || filterTag !== "near") return
    let active = true
    setLocation(null)
    setLocationError("")
    if (!navigator.geolocation) {
      setLocationError("Location is unavailable in this browser.")
      return
    }
    navigator.geolocation.getCurrentPosition(({ coords }) => {
      if (!active) return
      const point = { lat: coords.latitude, lng: coords.longitude }
      if (validCoordinates(point)) setLocation(point)
      else setLocationError("Could not determine your location.")
    }, error => {
      if (!active) return
      setLocationError(error.code === 1 ? "Allow location access in your browser to find nearby parking." : "Could not determine your location. Try again.")
    }, { enableHighAccuracy: true, timeout: 12_000, maximumAge: 30_000 })
    return () => { active = false }
  }, [tabMode, filterTag, locationRetry, user?.id])

  const displayLots = useMemo(() => {
    const q = searchQuery.trim().toLowerCase()

    const matches = q ? lots.filter(lot => [lot.name, lot.address, getLotEnterprise(lot, users)].some(value => value.toLowerCase().includes(q))) : lots
    if (filterTag !== "near") return matches
    if (!location) return []
    return matches.filter(validCoordinates)
      .map(lot => ({ lot, distance: distanceKm(location, lot) }))
      .filter(item => item.distance <= nearbyRadiusKm)
      .sort((a, b) => a.distance - b.distance)
      .map(item => item.lot)
  }, [lots, searchQuery, filterTag, users, location])
  const storePageCount = Math.max(1, Math.ceil(displayLots.length / passesPerPage))
  const currentStorePage = Math.min(storePage, storePageCount)
  const visibleDisplayLots = displayLots.slice((currentStorePage - 1) * passesPerPage, currentStorePage * passesPerPage)

  useEffect(() => setStorePage(1), [searchQuery, filterTag])

  return (
    <div style={{ display: "flex", flexDirection: "column", gap: "1.5rem" }}>
      <section className="driver-pass-header">
        <div className="relative z-10 min-w-0">
          <PageHeader title="Parking Passes" description="Choose a parking location to see its available pass offers." />
        </div>
        <span aria-hidden="true" className="driver-pass-header-mark"><UntitledIcon name="ticket" size={72} /></span>
      </section>

      {/* TOP NAVIGATION TABS */}
      <div
        style={{
          display: "flex",
          justifyContent: "space-between",
          alignItems: "center",
          flexWrap: "wrap",
          gap: "1rem",
          borderBottom: "1px solid var(--border)",
          paddingBottom: "0.75rem",
        }}
      >
        <div className="flex flex-wrap gap-2">
          <button
            type="button"
            className={tabMode === "store" ? "btn-primary" : "btn-outline"}
            onClick={() => setTabMode("store")}
            style={{
              padding: "0.45rem 1rem",
              fontSize: "0.85rem",
              fontWeight: 600,
              display: "inline-flex",
              alignItems: "center",
              gap: "0.45rem",
            }}
          >
            <UntitledIcon name="shopping-bag" size={15} />
            <span>Pass Marketplace</span>
          </button>
          <button
            type="button"
            className={tabMode === "my-passes" ? "btn-primary" : "btn-outline"}
            onClick={() => setTabMode("my-passes")}
            style={{
              padding: "0.45rem 1rem",
              fontSize: "0.85rem",
              fontWeight: 600,
              display: "inline-flex",
              alignItems: "center",
              gap: "0.45rem",
            }}
          >
            <UntitledIcon name="ticket" size={15} />
            <span>My Passes{subscriptions && ` (${passes.length})`}</span>
          </button>
          <button
            type="button"
            className={tabMode === "orders" ? "btn-primary" : "btn-outline"}
            onClick={() => setTabMode("orders")}
            style={{
              padding: "0.45rem 1rem",
              fontSize: "0.85rem",
              fontWeight: 600,
              display: "inline-flex",
              alignItems: "center",
              gap: "0.45rem",
            }}
          >
            <UntitledIcon name="clipboard" size={15} />
            <span>Order History{subscriptions && ` (${orders.length})`}</span>
          </button>
        </div>
      </div>

      {/* TAB 1: PASS STORE */}
      {tabMode === "store" && (
        <div
          style={{ display: "flex", flexDirection: "column", gap: "1.25rem" }}
        >
          {/* SEARCH & FILTER BAR */}
          <div
            className="card"
            style={{
              padding: "1rem 1.25rem",
              display: "flex",
              flexDirection: "column",
              gap: "0.85rem",
            }}
          >
            <div
              style={{
                display: "flex",
                gap: "0.75rem",
                alignItems: "center",
                flexWrap: "wrap",
              }}
            >
              <div style={{ position: "relative", flex: "1 1 320px" }}>
                <span
                  style={{
                    position: "absolute",
                    left: "0.85rem",
                    top: "50%",
                    transform: "translateY(-50%)",
                    color: "var(--muted)",
                    pointerEvents: "none",
                  }}
                >
                  <UntitledIcon name="search" size={17} />
                </span>
                <input
                  className="input sp-search-input"
                  value={searchQuery}
                  onChange={(e) => setSearchQuery(e.target.value)}
                  placeholder="Search by enterprise or parking lot name…"
                  style={{
                    paddingLeft: "2.4rem",
                    paddingRight: searchQuery ? "2.4rem" : "0.85rem",
                    width: "100%",
                    fontSize: "0.88rem",
                  }}
                />
                {searchQuery && (
                  <button
                    type="button"
                    onClick={() => setSearchQuery("")}
                    style={{
                      position: "absolute",
                      right: "0.75rem",
                      top: "50%",
                      transform: "translateY(-50%)",
                      background: "none",
                      border: "none",
                      color: "var(--muted)",
                      cursor: "pointer",
                      display: "inline-flex",
                      alignItems: "center",
                      justifyContent: "center",
                    }}
                  >
                    <UntitledIcon name="x" size={14} />
                  </button>
                )}
              </div>

            </div>
              <div role="group" aria-label="Filter parking locations" className="driver-pass-filters">
                {([
                  { id: "all", label: "All Hubs", icon: "grid" },
                  { id: "near", label: "Near You", icon: "map-pin" },
                ] as const).map(filter => (
                  <button key={filter.id} type="button" aria-pressed={filterTag === filter.id}
                    onClick={() => setFilterTag(filter.id)}>
                    <UntitledIcon name={filter.icon} size={15} />
                    {filter.label}
                  </button>
                ))}
              </div>
            {filterTag === "near" && !location ? (
              <div className="flex flex-wrap items-center gap-3 text-sm text-[var(--muted)]">
                <p role="status">{locationError || "Finding your location…"}</p>
                {locationError && <button type="button" className="btn-outline" onClick={() => setLocationRetry(value => value + 1)}>Try again</button>}
              </div>
            ) : <p role="status" className="text-sm text-[var(--muted)]">
              {displayLots.length} {displayLots.length === 1 ? "parking location" : "parking locations"}{filterTag === "near" ? " within 3 km, nearest first" : ""}
            </p>}
          </div>

          <div className="driver-passes-grid">
            {visibleDisplayLots.map((lot) => (
              <button key={lot.id} type="button" className="driver-pass-location driver-pass-reveal"
                aria-label={"View pass packages for " + lot.name} aria-haspopup="dialog"
                onClick={() => setSelectedLotForDetail(lot)}>
                <span aria-hidden="true" className="driver-pass-location-band">
                  <span className="driver-pass-location-icon"><UntitledIcon name="parking" size={23} /></span>
                  <span className="driver-pass-location-arrow"><UntitledIcon name="arrow-right" size={18} /></span>
                </span>
                <span className="driver-pass-location-copy">
                  <strong>{lot.name}</strong>
                  <span><UntitledIcon name="map-pin" size={14} aria-hidden="true" />{lot.address}</span>
                </span>
              </button>
            ))}
          </div>

          {storePageCount > 1 && <nav className="driver-passes-pagination" aria-label="Pass marketplace pages">
            <span>Showing {(currentStorePage - 1) * passesPerPage + 1}–{Math.min(currentStorePage * passesPerPage, displayLots.length)} of {displayLots.length} parking hubs</span>
            <div>
              <button type="button" className="btn-outline" disabled={currentStorePage === 1} onClick={() => setStorePage(Math.max(1, currentStorePage - 1))}>Previous</button>
              <span aria-current="page">Page {currentStorePage} of {storePageCount}</span>
              <button type="button" className="btn-outline" disabled={currentStorePage === storePageCount} onClick={() => setStorePage(Math.min(storePageCount, currentStorePage + 1))}>Next</button>
            </div>
          </nav>}

          {displayLots.length === 0 && (filterTag !== "near" || location) && (
            <div
              className="card"
              style={{
                padding: "3rem 1.5rem",
                textAlign: "center",
                color: "var(--muted)",
              }}
            >
              <div
                style={{
                  width: 56,
                  height: 56,
                  borderRadius: "50%",
                  background: "var(--primary)15",
                  color: "var(--primary)",
                  display: "inline-flex",
                  alignItems: "center",
                  justifyContent: "center",
                  margin: "0 auto 0.75rem",
                }}
              >
                <UntitledIcon name="search" size={26} />
              </div>
              <h3
                style={{
                  fontFamily: "Be Vietnam Pro",
                  fontWeight: 700,
                  fontSize: "1.2rem",
                  color: "var(--fg)",
                  margin: "0 0 0.5rem",
                }}
              >
                {filterTag === "near" ? "No matching parking locations within 3 km" : "No parking locations match your filters"}
              </h3>
              <p style={{ margin: "0 0 1rem", fontSize: "0.85rem" }}>
                Try another search or browse all parking locations.
              </p>
              <button
                type="button"
                className="btn-outline"
                onClick={() => {
                  setSearchQuery("")
                  setFilterTag("all")
                }}
              >
                Reset Search
              </button>
            </div>
          )}
        </div>
      )}

      {/* TAB 2: MY PASSES */}
      {tabMode === "my-passes" && (
        <div style={{ display: "flex", flexDirection: "column", gap: "1rem" }}>
          {passLoading ? <p role="status">Loading your passes…</p>
          : passError ? <div className="card grid gap-3 p-6 text-center">
            <p role="alert">{passError}</p>
            <button type="button" className="btn-outline justify-self-center" onClick={() => setPassRetry(value => value + 1)}>Retry</button>
          </div>
          : passes.length > 0 ? (
            <>
            <div className="driver-passes-grid">
              {visiblePasses.map((pass) => {
                const expiresAt = Date.parse(pass.expireAt ?? "")
                const isExpired = !pass.expireAt || expiresAt <= Date.now()
                const siteName = lots.find(lot => resolvePassServiceSiteId(lot.id) === pass.siteId)?.name
                const plate = pass.vehicleType === "CAR" || pass.vehicleType === "MOTORCYCLE"
                  ? formatVietnamesePlateValue(pass.licensePlate, pass.vehicleType)
                  : pass.licensePlate

                return (
                  <article key={pass.requestId} className="card driver-pass-reveal flex min-w-0 flex-col gap-4 p-4 sm:p-5">
                    <header className="flex flex-wrap items-center justify-between gap-2">
                      <span className="inline-flex items-center gap-2 text-sm font-semibold text-[var(--primary)]">
                        <UntitledIcon name="ticket" size={16} aria-hidden="true" />
                        {pass.productType === "MONTHLY" ? "Monthly Pass" : pass.productType === "YEARLY" ? "Annual Pass" : "Parking Pass"}
                      </span>
                      <span className={`inline-flex items-center gap-1.5 rounded-full border border-[var(--border)] bg-[var(--raised)] px-2.5 py-1 text-xs font-semibold ${isExpired ? "text-[var(--muted)]" : "text-[var(--primary)]"}`}>
                        <UntitledIcon name={isExpired ? "clock" : "check-circle"} size={14} aria-hidden="true" />
                        {isExpired ? "Expired" : "Active"}
                      </span>
                    </header>

                    <div className="grid justify-items-start gap-2">
                      <h4 className="m-0 text-lg font-bold leading-snug text-[var(--fg)]">{siteName || "Parking site"}</h4>
                      {plate && <span className="inline-block max-w-full rounded-md border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1 font-mono text-base font-semibold text-[var(--fg)]">{plate}</span>}
                    </div>

                    <dl className="m-0 grid grid-cols-2 gap-x-3 gap-y-3 rounded-xl bg-[var(--raised)] p-3 text-sm">
                      <div>
                        <dt className="text-[var(--muted)]">Starts</dt>
                        <dd className="m-0 mt-1 font-semibold">{pass.activeAt ? new Date(pass.activeAt).toLocaleDateString("en-GB") : "—"}</dd>
                      </div>
                      <div>
                        <dt className="text-[var(--muted)]">Expires</dt>
                        <dd className="m-0 mt-1 font-semibold">{Number.isFinite(expiresAt) ? new Date(expiresAt).toLocaleDateString("en-GB") : "—"}</dd>
                      </div>
                      <div className="col-span-2 flex flex-wrap items-baseline justify-between gap-x-3 gap-y-1 border-t border-[var(--border)] pt-3">
                        <dt className="text-[var(--muted)]">Amount</dt>
                        <dd className="m-0 font-bold">{pass.amount === null ? "—" : `${pass.amount.toLocaleString("vi-VN")} ${pass.currency ?? "VND"}`}</dd>
                      </div>
                    </dl>

                    <footer className="mt-auto grid gap-2 border-t border-dashed border-[var(--border)] pt-3 text-sm">
                      <div className="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-1">
                        <span className="text-[var(--muted)]">Digital Pass ID</span>
                        <code className="font-semibold text-[var(--fg)]">{pass.requestId.slice(0, 10)}</code>
                      </div>
                      {!isExpired && <span className="inline-flex items-center gap-1.5 text-[var(--primary)]">
                        <UntitledIcon name="shield" size={15} aria-hidden="true" /> Automated gate access
                      </span>}
                      {!siteName && <details className="text-[var(--muted)]">
                        <summary className="cursor-pointer">Site details</summary>
                        <code className="mt-1 block">{pass.siteId}</code>
                      </details>}
                    </footer>
                  </article>
                )
              })}
            </div>
            {passPageCount > 1 && <nav className="driver-passes-pagination" aria-label="Pass pages">
              <span>Showing {(currentPassPage - 1) * passesPerPage + 1}–{Math.min(currentPassPage * passesPerPage, passes.length)} of {passes.length} passes</span>
              <div>
                <button type="button" className="btn-outline" disabled={currentPassPage === 1} onClick={() => setPassPage(Math.max(1, currentPassPage - 1))}>Previous</button>
                <span aria-current="page">Page {currentPassPage} of {passPageCount}</span>
                <button type="button" className="btn-outline" disabled={currentPassPage === passPageCount} onClick={() => setPassPage(Math.min(passPageCount, currentPassPage + 1))}>Next</button>
              </div>
            </nav>}
            </>
          ) : (
            <div
              className="card"
              style={{
                padding: "3rem 1.5rem",
                textAlign: "center",
                color: "var(--muted)",
              }}
            >
              <div
                style={{
                  width: 56,
                  height: 56,
                  borderRadius: "50%",
                  background: "var(--primary)15",
                  color: "var(--primary)",
                  display: "inline-flex",
                  alignItems: "center",
                  justifyContent: "center",
                  margin: "0 auto 0.75rem",
                }}
              >
                <UntitledIcon name="ticket" size={26} />
              </div>
              <h3
                style={{
                  fontFamily: "Be Vietnam Pro",
                  fontWeight: 700,
                  fontSize: "1.2rem",
                  color: "var(--fg)",
                  margin: "0 0 0.5rem",
                }}
              >
                You have no active parking passes
              </h3>
              <p style={{ margin: "0 0 1rem", fontSize: "0.85rem" }}>
                Browse our Pass Marketplace to subscribe to monthly or annual
                packages for your regular parking destinations.
              </p>
              <button
                type="button"
                className="btn-primary"
                onClick={() => setTabMode("store")}
              >
                Browse Pass Marketplace
              </button>
            </div>
          )}
        </div>
      )}

      {/* TAB 3: ORDER HISTORY */}
      {tabMode === "orders" && (
        <div style={{ display: "flex", flexDirection: "column", gap: "1rem" }}>
          {passLoading ? <p role="status">Loading your pass orders…</p>
          : passError ? <div className="card grid gap-3 p-6 text-center">
            <p role="alert">{passError}</p>
            <button type="button" className="btn-outline justify-self-center" onClick={() => setPassRetry(value => value + 1)}>Retry</button>
          </div>
          : orders.length > 0 ? (
            <ul className="@container m-0 grid list-none gap-3 p-0">
              {orders.map(order => {
                const isActive = order.state === "ACTIVE"
                const siteName = lots.find(lot => resolvePassServiceSiteId(lot.id) === order.siteId)?.name
                const date = order.activeAt ?? order.paymentExpiresAt
                const dateText = date && (order.activeAt
                  ? new Date(date).toLocaleDateString("en-GB")
                  : new Date(date).toLocaleString("en-GB"))

                return (
                  <li key={order.requestId} className="card grid min-w-0 gap-4 p-4 @min-[48rem]:grid-cols-[minmax(0,1.3fr)_minmax(0,0.85fr)_minmax(0,1fr)] @min-[48rem]:items-center @min-[48rem]:gap-5 @min-[48rem]:px-5">
                    <div className="flex min-w-0 items-center gap-3">
                      <span className="grid size-11 shrink-0 place-items-center rounded-xl bg-[var(--raised)] text-[var(--primary)]">
                        <UntitledIcon name="ticket" size={20} aria-hidden="true" />
                      </span>
                      <div className="min-w-0">
                        <p className="m-0 text-sm font-medium text-[var(--muted)]">
                          {order.productType === "MONTHLY" ? "Monthly Pass" : order.productType === "YEARLY" ? "Annual Pass" : "Parking Pass"}
                        </p>
                        <h3 className="m-0 mt-0.5 text-base font-bold leading-snug [overflow-wrap:anywhere]">
                          {siteName || order.licensePlate || "Parking site"}
                        </h3>
                      </div>
                    </div>

                    <dl className="m-0 flex flex-wrap items-start gap-x-5 gap-y-2 border-t border-[var(--border)] pt-3 text-sm @min-[48rem]:flex-col @min-[48rem]:border-t-0 @min-[48rem]:border-s @min-[48rem]:ps-5 @min-[48rem]:pt-0">
                      {date && <div>
                        <dt className="text-[var(--muted)]">{order.activeAt ? "Active from" : "Pay by"}</dt>
                        <dd className="m-0 mt-0.5 font-semibold tabular-nums"><time dateTime={date}>{dateText}</time></dd>
                      </div>}
                      <div>
                        <dt className="text-[var(--muted)]">Request ID</dt>
                        <dd className="m-0 mt-0.5 font-mono text-sm">{order.requestId.slice(0, 8)}</dd>
                      </div>
                    </dl>

                    <div className="flex min-w-0 flex-wrap items-center justify-between gap-x-3 gap-y-3 border-t border-[var(--border)] pt-3 @min-[48rem]:justify-end @min-[48rem]:border-t-0 @min-[48rem]:pt-0">
                      <div className="grid min-w-0 justify-items-start gap-1.5 @min-[48rem]:justify-items-end">
                        <strong className="text-lg font-bold tabular-nums text-[var(--primary)] [overflow-wrap:anywhere]">
                          {order.amount?.toLocaleString("vi-VN")} {order.currency ?? "VND"}
                        </strong>
                        <span className={`inline-flex max-w-full items-center gap-1.5 rounded-full px-2.5 py-1 text-xs font-semibold ${isActive ? "bg-[var(--status-available-bg)] text-[var(--badge-success-fg)]" : "bg-[var(--status-reserved-bg)] text-[var(--badge-warning-fg)]"}`}>
                          <UntitledIcon name={isActive ? "check-circle" : "clock"} size={14} className="shrink-0" aria-hidden="true" />
                          {orderStatusLabels[order.state]}
                        </span>
                      </div>
                      {isActive && order.productType === "MONTHLY" && order.paymentOrderId && (
                        <ReservationInvoice orderId={order.paymentOrderId} title="Monthly pass invoice" />
                      )}
                    </div>
                  </li>
                )
              })}
            </ul>
          ) : (
            <div
              className="card"
              style={{
                padding: "3rem 1.5rem",
                textAlign: "center",
                color: "var(--muted)",
              }}
            >
              <div
                style={{
                  width: 56,
                  height: 56,
                  borderRadius: "50%",
                  background: "var(--primary)15",
                  color: "var(--primary)",
                  display: "inline-flex",
                  alignItems: "center",
                  justifyContent: "center",
                  margin: "0 auto 0.75rem",
                }}
              >
                <UntitledIcon name="clipboard" size={26} />
              </div>
              <h3
                style={{
                  fontFamily: "Be Vietnam Pro",
                  fontWeight: 700,
                  fontSize: "1.2rem",
                  color: "var(--fg)",
                  margin: "0 0 0.5rem",
                }}
              >
                No pass purchase orders yet
              </h3>
            </div>
          )}
        </div>
      )}

      {selectedLotForDetail && (
        <PassOffersDialog siteId={selectedLotForDetail.id} name={selectedLotForDetail.name}
          address={selectedLotForDetail.address} onClose={() => setSelectedLotForDetail(null)} />
      )}
    </div>
  )
}
