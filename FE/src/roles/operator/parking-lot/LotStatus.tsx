import { useEffect, useState, type CSSProperties } from "react"
import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import { Parking3DViewer } from "../../../components/3d/Parking3DViewer"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { PageHeader } from "../../../components/ui/PageHeader"
import { ErrorBoundary } from "../../../components/feedback/ErrorBoundary"
import { ParkingStatus, type ParkingStatusKind } from "../../../components/ui/ParkingStatus"
import { StaleDataBanner, STALE_DIM_OPACITY } from "../../../components/ui/StaleDataBanner"
import {
  SLOT_VISUAL_STATE_HEX,
  SLOT_VISUAL_STATE_LABELS,
} from "../../../lib/3d/parking3DConfig"
import {
  availabilityQualityLabel,
  formatAvailabilityMeasure,
  formatSlotLabel,
  type OperationalLayoutProjection,
  type PhysicalState,
  type ReservationState,
  type SlotVisualState,
} from "../../../lib/operationalLayout"
import { SlotInspectionModal } from "./SlotInspectionModal"
import { reservationApi, type OperatorSite } from "../../../lib/operatorApi"
import { invalidateOperatorParkingSessions } from "../../../lib/operatorRealtimeResources"
import type { LayoutConnectionState, LayoutSyncOutcome } from "../../../lib/operatorLayoutLive"
import { SlotManagement } from "../parking-slots/SlotManagement"
import { useLotStatus, floorKeyFor, type LotVisualFilter } from "./useLotStatus"
import { formatMaintenanceScope } from "../../../lib/structureRules"

interface LotStatusProps {
  lot: OperatorSite | null
  initialSlotCode?: string
  initialStatusFilter?: LotVisualFilter
  layout?: OperationalLayoutProjection | null
  onRefreshLayout?: () => Promise<OperationalLayoutProjection | null | void>
  refreshOnResume?: boolean
  connectionState?: LayoutConnectionState
  syncState?: LayoutSyncOutcome | "pending"
}

const KPI_ORDER: SlotVisualState[] = [
  "available",
  "occupied",
  "reserved",
  "backup",
  "maintenance",
  "unknown",
  "unavailable",
]

const PARKING_STATUS_KINDS: Partial<Record<SlotVisualState, ParkingStatusKind>> = {
  available: "available",
  occupied: "occupied",
  reserved: "reserved",
  maintenance: "maintenance",
}

const PHYSICAL_LABELS: Record<PhysicalState, string> = {
  AVAILABLE: "Available",
  OCCUPIED: "Occupied",
  UNKNOWN: "Unknown",
  MAINTENANCE: "Maintenance",
  UNAVAILABLE: "Unavailable",
}

const RESERVATION_LABELS: Record<ReservationState, string> = {
  UNRESERVED: "None",
  RESERVED: "Reserved",
  PROTECTED: "Protected",
  BACKUP: "Backup",
}

const RESERVATION_TONE: Record<ReservationState, string> = {
  UNRESERVED: "text-[var(--muted)]",
  RESERVED: "bg-[var(--status-reserved-bg)] text-[var(--reserved)]",
  PROTECTED: "bg-[var(--status-reserved-bg)] text-[var(--reserved)]",
  // BACKUP is painted from SLOT_VISUAL_STATE_HEX.backup so the list column, the
  // 2D grid, the 3D scene and the legend all use one cyan. The theme's
  // `--backup` token is a different, muted violet and would read as `unknown`.
  BACKUP: "",
}

/**
 * Inline tone for the reservation cell. Only BACKUP needs one: the other
 * reservation states are already covered by theme classes, and giving BACKUP a
 * class would need a CSS rule outside this module's ownership.
 */
function reservationToneStyle(state: ReservationState | null): CSSProperties | undefined {
  if (state !== "BACKUP") return undefined
  const hex = SLOT_VISUAL_STATE_HEX.backup
  return { color: hex, backgroundColor: `${hex}1f` }
}

function VisualStateChip({ state }: { state: SlotVisualState }) {
  const hex = SLOT_VISUAL_STATE_HEX[state]
  return (
    <span
      className="inline-flex items-center gap-1.5 rounded px-2 py-0.5 text-xs font-semibold uppercase tracking-wide"
      style={{ color: hex, backgroundColor: `${hex}1f` }}
      aria-label={SLOT_VISUAL_STATE_LABELS[state]}
    >
      <span
        aria-hidden="true"
        className="h-2 w-2 rounded-full"
        style={{ backgroundColor: hex }}
      />
      {SLOT_VISUAL_STATE_LABELS[state]}
    </span>
  )
}

function slotStateStyle(state: SlotVisualState): CSSProperties | undefined {
  // Theme CSS covers available/occupied/reserved/maintenance by `data-status`.
  // The remaining states — including `backup` — have no rule, so they are
  // painted inline from the shared hex vocabulary and stay recognisable at the
  // small tile size.
  if (state !== "unknown" && state !== "unavailable" && state !== "backup") return undefined
  const hex = SLOT_VISUAL_STATE_HEX[state]
  return { borderColor: hex, backgroundColor: `${hex}1f`, color: hex }
}

const SERVICE_AVAILABILITY_LABELS: Record<string, string> = {
  MAINTENANCE: "Closed for maintenance",
  MAINTENANCE_UNCERTAIN: "Maintenance in progress (enforcement unconfirmed)",
  SCHEDULED: "Maintenance scheduled",
}

const AVAILABILITY_STATUS_COPY: Record<string, { label: string; className: string }> = {
  evaluated: {
    label: "Evaluated",
    className: "bg-emerald-500/15 text-emerald-700 dark:text-emerald-300",
  },
  degraded: {
    label: "Degraded",
    className: "bg-amber-500/15 text-amber-700 dark:text-amber-300",
  },
  unavailable: {
    label: "Unavailable",
    className: "bg-slate-500/20 text-slate-700 dark:text-slate-300",
  },
  drift: {
    label: "Revision drift",
    className: "bg-rose-500/15 text-rose-700 dark:text-rose-300",
  },
}

const QUALITY_BADGE_CLASSES: Record<string, string> = {
  exact: "bg-emerald-500/15 text-emerald-700 dark:text-emerald-300",
  lowerBound: "bg-amber-500/15 text-amber-700 dark:text-amber-300",
  inapplicable: "bg-slate-500/15 text-slate-600 dark:text-slate-300",
  unknown: "bg-violet-500/15 text-violet-700 dark:text-violet-300",
}

export function LotStatus({
  lot,
  initialSlotCode = "",
  initialStatusFilter = "all",
  layout: layoutProp,
  onRefreshLayout,
  refreshOnResume,
  connectionState,
  syncState,
}: LotStatusProps) {
  const [slotOperations, setSlotOperations] = useState(initialStatusFilter === "maintenance" ? "maintenance" : "backup")
  const {
    viewMode, setViewMode, selectedFloor, setSelectedFloor, selectedZone, setSelectedZone,
    vehicleTypeFilter, setVehicleTypeFilter, statusFilter, setStatusFilter, searchQuery, setSearchQuery,
    inspectedSlot, setInspectedSlot, threeError, setThreeError, isOutdoor, availableZones,
    site, allSlots, filteredSlots, counts, slotView, layout, availabilitySummary, serviceAvailability,
    scanSlots, isScanning, lastScanAt, scanError,
    isStale, staleAgeSeconds, isRefreshing, refreshLayout,
  } = useLotStatus(lot, initialSlotCode, initialStatusFilter, {
    layout: layoutProp,
    refreshLayout: onRefreshLayout,
    refreshOnResume,
    connectionState,
    syncState,
  })

  // A live status change can move a slot out of the current filter while its
  // details are open. Keep the inspection until that slot actually disappears.
  useEffect(() => {
    if (!inspectedSlot) return
    const current = allSlots.find((slot) => slot.id === inspectedSlot.id) ?? null
    if (current !== inspectedSlot) setInspectedSlot(current)
  }, [allSlots, inspectedSlot, setInspectedSlot])

  if (!site) {
    return (
      <div className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-8 text-center text-sm text-[var(--muted)]">
        No active parking lot selected.
      </div>
    )
  }
  const activeSite = site

  const dimStyle: CSSProperties | undefined = isStale
    ? { opacity: STALE_DIM_OPACITY }
    : undefined

  const activeFloorKey = floorKeyFor(site?.lotType, selectedFloor)
  const maintenanceSlots = allSlots.filter(slot => slotView(slot).physicalState === "MAINTENANCE")
  const inspectedLiveSlot = inspectedSlot ? allSlots.find(slot => slot.id === inspectedSlot.id) : undefined
  const inspectedLiveView = inspectedLiveSlot ? slotView(inspectedLiveSlot) : undefined

  async function handleManualScan(plate: string, slotId: string) {
    const { sessionId } = await reservationApi.findActiveParkingSessionByPlate(activeSite.id, plate)
    const session = await reservationApi.scanParkingSession(activeSite.id, sessionId, slotId)
    if (session.currentSlotId !== slotId) {
      invalidateOperatorParkingSessions(activeSite.id, "invalidation")
      await refreshLayout()
      throw new Error(session.currentSlotId
        ? `This session is already assigned to slot ${session.slotNumber ?? "another slot"}.`
        : "The session was not assigned to this slot. Refresh and try again.")
    }

    invalidateOperatorParkingSessions(activeSite.id, "mutation")
    await refreshLayout()
  }

  return (
    <div className="space-y-6">
      <PageHeader title="Parking Structure & Slot Monitoring" eyebrow={<>{isOutdoor ? "Single-Level Facility" : `Multi-Level Facility (${site.floors} Floors)`} · {site.totalSlots} total slots</>} description="Live digital twin, floor navigation, and real-time physical space supervision." actions={<div className="flex flex-wrap items-center gap-1 rounded-lg border border-[var(--border)] bg-[var(--card)] p-1">
          <button
            type="button"
            className={`flex min-h-[44px] grow items-center justify-center gap-1.5 whitespace-nowrap rounded-md px-2 py-1.5 text-xs font-semibold transition sm:min-h-0 sm:px-3 ${
              viewMode === "3d"
                ? "bg-[var(--action)] text-[var(--action-fg)]"
                : "text-[var(--muted)] hover:text-[var(--fg)]"
            }`}
            onClick={() => {
              setViewMode("3d")
              setThreeError(false)
            }}
          >
            <UntitledIcon name="parking" size={15} /> 3D Digital Twin
          </button>
          <button
            type="button"
            className={`flex min-h-[44px] grow items-center justify-center gap-1.5 whitespace-nowrap rounded-md px-2 py-1.5 text-xs font-semibold transition sm:min-h-0 sm:px-3 ${
              viewMode === "grid"
                ? "bg-[var(--action)] text-[var(--action-fg)]"
                : "text-[var(--muted)] hover:text-[var(--fg)]"
            }`}
            onClick={() => setViewMode("grid")}
          >
            <UntitledIcon name="grid" size={13} /> 2D Grid Map
          </button>
          <button
            type="button"
            className={`flex min-h-[44px] grow items-center justify-center gap-1.5 whitespace-nowrap rounded-md px-2 py-1.5 text-xs font-semibold transition sm:min-h-0 sm:px-3 ${
              viewMode === "list"
                ? "bg-[var(--action)] text-[var(--action-fg)]"
                : "text-[var(--muted)] hover:text-[var(--fg)]"
            }`}
            onClick={() => setViewMode("list")}
          >
            <UntitledIcon name="clipboard" size={13} /> Slot List
          </button>
        </div>} />

      {serviceAvailability && SERVICE_AVAILABILITY_LABELS[serviceAvailability.state] && (
        <section aria-label="Service availability" className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-3 text-xs">
          <div className="flex flex-wrap items-center gap-2">
            <ParkingStatus status="maintenance" />
            <span className="font-semibold text-[var(--fg)]">{SERVICE_AVAILABILITY_LABELS[serviceAvailability.state]}</span>
            {serviceAvailability.closedUntil && (
              <span className="text-[var(--muted)]">until {new Date(serviceAvailability.closedUntil).toLocaleString()}</span>
            )}
            <span className="text-[var(--muted)]">
              {serviceAvailability.activeWindows.length} active schedule{serviceAvailability.activeWindows.length === 1 ? "" : "s"}
            </span>
          </div>
          {serviceAvailability.reason && <p className="mt-1 text-[var(--muted)]">{serviceAvailability.reason}</p>}
          <p className="mt-1 text-[var(--muted)]">Read-only: the parking owner manages maintenance schedules.</p>
        </section>
      )}

      <div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-xs text-[var(--muted)]">
          Check-in camera events remain pending until the next scan.
          {lastScanAt ? ` Last scan ${new Date(lastScanAt).toLocaleTimeString()}.` : ""}
        </p>
        {scanError && <p role="alert" className="w-full text-xs text-[var(--danger)]">{scanError}</p>}
        <button
          type="button"
          className="btn-primary flex items-center gap-1.5 text-xs py-1.5 px-3"
          onClick={scanSlots}
          disabled={isScanning}
        >
          <UntitledIcon name="scan" size={14} />
          {isScanning ? "AI scanning..." : "Scan now"}
        </button>
      </div>

      {isStale && (
        <div className="flex flex-wrap items-start gap-2">
          <StaleDataBanner ageSeconds={staleAgeSeconds} className="flex-1" />
          <button
            type="button"
            className="btn-outline text-xs py-1.5 px-3"
            onClick={() => void refreshLayout()}
            disabled={isRefreshing}
          >
            {isRefreshing ? "Refreshing…" : "Retry now"}
          </button>
        </div>
      )}

      {/* Mini Stat Summary — two-axis counts */}
      <div className="parking-kpi-strip transition-opacity duration-300" style={dimStyle} data-stale={isStale ? "true" : undefined}>
        {KPI_ORDER.map((state) => {
          const kind = PARKING_STATUS_KINDS[state]
          return (
            <div className="parking-kpi" key={state}>
              {kind ? <ParkingStatus status={kind} /> : <VisualStateChip state={state} />}
              <strong>{counts[state]}</strong>
            </div>
          )
        })}
      </div>

      {/* Authoritative whole-site CAR availability from Operations .3b (SPARK-407-B/C).
          Whole-site totals never derive from floor/zone filters or legacy local metrics. */}
      {availabilitySummary && (
        <section
          aria-label="Site CAR Availability"
          className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-4 space-y-3 transition-opacity duration-300"
          style={dimStyle}
        >
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex flex-wrap items-center gap-2">
              <h2 className="text-sm font-semibold text-[var(--fg)]">Site CAR Availability</h2>
              <span
                className={`rounded px-2 py-0.5 text-[11px] font-semibold uppercase tracking-wide ${
                  (AVAILABILITY_STATUS_COPY[availabilitySummary.status] ?? AVAILABILITY_STATUS_COPY.unavailable).className
                }`}
              >
                {(AVAILABILITY_STATUS_COPY[availabilitySummary.status] ?? AVAILABILITY_STATUS_COPY.unavailable).label}
              </span>
              {availabilitySummary.reason && (
                <span className="text-xs font-mono text-[var(--muted)]">{availabilitySummary.reason}</span>
              )}
            </div>
            <span className="text-[11px] text-[var(--muted)]">
              Whole-site certified measures (independent of floor/zone filters)
            </span>
          </div>

          {availabilitySummary.notice && (
            <p role="status" className="text-xs text-[var(--muted)]">
              {availabilitySummary.notice}
            </p>
          )}

          <div className="grid gap-3 sm:grid-cols-3">
            {[
              { key: "g", title: "General availability (G)", measure: availabilitySummary.g },
              { key: "w", title: "Walk-in availability (W)", measure: availabilitySummary.w },
              { key: "b", title: "Interval availability (B)", measure: availabilitySummary.b },
            ].map((item) => {
              const qualityClass = QUALITY_BADGE_CLASSES[item.measure.quality] ?? QUALITY_BADGE_CLASSES.unknown
              return (
                <div
                  key={item.key}
                  className="rounded-lg border border-[var(--border)] bg-[var(--bg)] p-3 space-y-1.5"
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-xs font-medium text-[var(--muted)]">{item.title}</span>
                    <span className={`rounded px-1.5 py-0.5 text-[10px] font-semibold uppercase ${qualityClass}`}>
                      {availabilityQualityLabel(item.measure.quality)}
                    </span>
                  </div>
                  <p className="text-sm font-semibold text-[var(--fg)]">
                    {formatAvailabilityMeasure(item.measure)}
                  </p>
                </div>
              )
            })}
          </div>
        </section>
      )}

      {/* Navigation Filter Bar */}
      <div
        className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-4 space-y-3 transition-opacity duration-300"
        style={dimStyle}
        data-stale={isStale ? "true" : undefined}
      >
        <div className="flex flex-wrap items-center justify-between gap-3">
          {/* Level / Floor Selector: ONLY shown if NOT outdoor */}
          {!isOutdoor && site.floors > 1 ? (
            <div className="flex items-center gap-1.5">
              <span className="text-xs font-semibold text-[var(--muted)]">Level:</span>
              <div className="flex gap-1">
                {site.floors > 1 && (
                  <button
                    type="button"
                    onClick={() => {
                      setSelectedFloor("all")
                      setSelectedZone("all")
                    }}
                    className={`rounded-md px-2.5 py-1 text-xs font-bold transition ${
                      selectedFloor === "all"
                        ? "bg-[var(--action)] text-[var(--action-fg)]"
                        : "bg-[var(--bg)] text-[var(--muted)] hover:text-[var(--fg)] border border-[var(--border)]"
                    }`}
                  >
                    Toàn bộ
                  </button>
                )}
                {Array.from({ length: site.floors }, (_, i) => i + 1).map((floor) => (
                  <button
                    key={floor}
                    type="button"
                    onClick={() => {
                      setSelectedFloor(floor)
                      setSelectedZone("all")
                    }}
                    className={`rounded-md px-2.5 py-1 text-xs font-bold transition ${
                      selectedFloor === floor
                        ? "bg-[var(--action)] text-[var(--action-fg)]"
                        : "bg-[var(--bg)] text-[var(--muted)] hover:text-[var(--fg)] border border-[var(--border)]"
                    }`}
                  >
                    Floor {floor}
                  </button>
                ))}
              </div>
            </div>
          ) : (
            <div className="flex items-center gap-1 text-xs font-semibold text-[var(--muted)]">
              <UntitledIcon name="map-pin" size={14} />
              <span>Ground Single-Level Facility</span>
            </div>
          )}

          {/* Search by Slot Code */}
          <div className="relative">
            <input
              className="rounded-lg border border-[var(--border)] bg-[var(--bg)] px-3 py-1.5 text-xs text-[var(--fg)] outline-none focus:border-[var(--primary)] uppercase font-mono w-44"
              aria-label="Find a parking space by code"
              placeholder="Find space (e.g. A-001)"
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
            />
          </div>
        </div>

        {/* Secondary Zone & Status Filter Pills */}
        <div className="flex flex-wrap items-center gap-2 pt-2 border-t border-[var(--border)] text-xs">
          <span className="text-[var(--muted)] font-medium">Filters:</span>

          {/* Vehicle Type */}
          <RoundedSelect
            className="rounded border border-[var(--border)] bg-[var(--bg)] px-2 py-1 text-xs text-[var(--fg)]"
            value={vehicleTypeFilter}
            onChange={(e) => setVehicleTypeFilter(e.target.value as "all" | "car" | "motorcycle")}
          >
            <option value="all">All Vehicle Types</option>
            <option value="car">Car</option>
            <option value="motorcycle">Motorcycle</option>
          </RoundedSelect>

          {/* Status dimension */}
          <RoundedSelect
            className="rounded border border-[var(--border)] bg-[var(--bg)] px-2 py-1 text-xs text-[var(--fg)]"
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value as typeof statusFilter)}
          >
            <option value="all">All Status Dimensions</option>
            <option value="available">Vacant (Available)</option>
            <option value="occupied">Occupied (In-Use)</option>
            <option value="reserved">Reserved / Protected</option>
            <option value="backup">Designated Backup</option>
            <option value="maintenance">Maintenance</option>
            <option value="unknown">Unknown / Not Reporting</option>
            <option value="unavailable">Unavailable / Blocked</option>
          </RoundedSelect>

          {/* Zone Selector */}
          {availableZones.length > 0 && (
            <RoundedSelect
              className="rounded border border-[var(--border)] bg-[var(--bg)] px-2 py-1 text-xs text-[var(--fg)]"
              value={selectedZone}
              onChange={(e) => setSelectedZone(e.target.value)}
            >
              <option value="all">All Zones</option>
              {availableZones.map((z) => (
                <option key={z.id} value={z.id}>
                  {z.name}
                </option>
              ))}
            </RoundedSelect>
          )}

          <span className="ml-auto flex flex-wrap items-center gap-2 text-xs text-[var(--muted)]">
            <span>Filters apply to the 3D map, grid and list.</span>
            <span>Showing {filteredSlots.length} / {allSlots.length} slots</span>
          </span>
        </div>
      </div>

      {/* VIEW MODE 1: 3D Digital Twin Viewer */}
      {viewMode === "3d" && (
        <div className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-4 relative">
          {threeError ? (
            <div className="p-8 text-center text-xs text-[var(--muted)] space-y-3" style={dimStyle}>
              <UntitledIcon name="alert" size={24} />
              <p>3D model asset could not be initialized. Switched to fallback 2D grid.</p>
              <button
                type="button"
                className="btn-primary text-xs py-1.5 px-3"
                onClick={() => setViewMode("grid")}
              >
                Open 2D Grid Map
              </button>
            </div>
          ) : (
            <div>
              <div className="flex items-center justify-between mb-2">
                <span className="text-xs font-semibold text-[var(--muted)]">
                  Three.js Real-time View · Click any slot mesh to inspect or highlight
                </span>
                <span className="text-xs text-[var(--primary)] font-mono">
                  {site.modelFileName || "Procedural Lot Engine"}
                </span>
              </div>
              <ErrorBoundary name="Parking 3D viewer">
                <Parking3DViewer
                  modelUrl={site.modelUrl}
                  lotType={site.lotType}
                  activeFloor={activeFloorKey}
                  slots={filteredSlots}
                  layout={layout}
                  showStaleBanner={false}
                  selectedSlotId={inspectedSlot?.id ?? null}
                  focusSlotId={searchQuery.trim() && filteredSlots.length === 1 ? filteredSlots[0].id : null}
                  availabilityNeutral={availabilitySummary?.isNeutral === true}
                  expectedModelAssetRevision={site.modelAssetRevision ?? null}
                  expectedRegisteredMappingRevision={site.registeredMappingRevision ?? null}
                  onSelectSlot={(slot) => setInspectedSlot(filteredSlots.find((item) => item.id === slot.id) ?? null)}
                  height={420}
                  interactive={true}
                />
              </ErrorBoundary>
            </div>
          )}
        </div>
      )}

      {/* VIEW MODE 2: 2D Interactive Grid Map */}
      {viewMode === "grid" && (
        <div className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-5 transition-opacity duration-300" style={dimStyle}>
          <div className="mb-4 flex items-center justify-between">
            <div>
              <h3 className="font-bold text-sm text-[var(--fg)]">
                2D Schematic Map — {isOutdoor ? "Ground Zone Grid" : selectedFloor === "all" ? "Toàn bộ" : `Floor ${selectedFloor}`}
              </h3>
              <p className="text-xs text-[var(--muted)]">
                Physical and reservation states are shown separately. Select a space for details.
              </p>
            </div>
            <div className="flex flex-wrap items-center gap-2">
              <ParkingStatus status="available" compact />
              <ParkingStatus status="occupied" compact />
              <ParkingStatus status="reserved" compact />
              <VisualStateChip state="backup" />
              <ParkingStatus status="maintenance" compact />
              <VisualStateChip state="unknown" />
              <VisualStateChip state="unavailable" />
            </div>
          </div>

          {filteredSlots.length === 0 ? (
            <div className="p-8 text-center text-xs text-[var(--muted)]">
              No parking spaces found matching the active filter.
            </div>
          ) : (
            <div className="grid grid-cols-4 sm:grid-cols-6 md:grid-cols-8 lg:grid-cols-12 gap-2">
              {filteredSlots.map((slot) => {
                const view = slotView(slot)
                const kind = PARKING_STATUS_KINDS[view.visualState]
                const isSelected = inspectedSlot?.id === slot.id
                const reservationLabel = view.reservationState
                  ? RESERVATION_LABELS[view.reservationState]
                  : "Unknown"

                return (
                  <button
                    key={slot.id}
                    type="button"
                    onClick={() => setInspectedSlot(slot)}
                    className={`parking-space${isSelected ? " is-selected" : ""}`}
                    data-status={view.visualState}
                    style={slotStateStyle(view.visualState)}
                    aria-label={`Space ${formatSlotLabel(slot.number)}, ${SLOT_VISUAL_STATE_LABELS[view.visualState]}, physical ${PHYSICAL_LABELS[view.physicalState]}, reservation ${reservationLabel}, ${slot.vehicleType}`}
                    aria-pressed={isSelected}
                  >
                    <strong>{formatSlotLabel(slot.number)}</strong>
                    {kind ? <ParkingStatus status={kind} compact /> : <VisualStateChip state={view.visualState} />}
                  </button>
                )
              })}
            </div>
          )}
        </div>
      )}

      {/* VIEW MODE 3: Detailed Slot Table */}
      {viewMode === "list" && (
        <div className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-5 transition-opacity duration-300" style={dimStyle}>
          <div className="overflow-x-auto rounded-lg border border-[var(--border)] bg-[var(--bg)]">
            <table role="table" className="sp-adaptive-table w-full text-left text-xs min-w-[650px]">
              <thead className="border-b border-[var(--border)] bg-[var(--card)] text-[var(--muted)] font-semibold">
                <tr role="row">
                  <th scope="col" role="columnheader" className="px-4 py-3">Slot Code</th>
                  <th scope="col" role="columnheader" className="px-4 py-3">Level / Zone</th>
                  <th scope="col" role="columnheader" className="px-4 py-3">Vehicle Type</th>
                  <th scope="col" role="columnheader" className="px-4 py-3">Physical State</th>
                  <th scope="col" role="columnheader" className="px-4 py-3">Reservation State</th>
                  <th scope="col" role="columnheader" className="px-4 py-3 text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[var(--border)]">
                {filteredSlots.length === 0 ? (
                  <tr role="row">
                    <td role="cell" colSpan={6} className="px-4 py-8 text-center text-[var(--muted)]">
                      No slots found matching the criteria.
                    </td>
                  </tr>
                ) : (
                  filteredSlots.map((slot) => {
                    const view = slotView(slot)
                    const hex = SLOT_VISUAL_STATE_HEX[view.visualState]
                    const reservationLabel = view.reservationState
                      ? RESERVATION_LABELS[view.reservationState]
                      : "Unknown"

                    return (
                      <tr role="row" key={slot.id} className="hover:bg-[var(--card)]/50 transition">
                        <td role="cell" data-label="Slot code" className="px-4 py-3 font-mono font-bold text-[var(--fg)]">
                          {formatSlotLabel(slot.number)}
                        </td>
                        <td role="cell" data-label="Level / zone" className="px-4 py-3 text-[var(--muted)]">
                          {isOutdoor ? "Ground Area" : `Floor ${slot.floor}`}
                        </td>
                        <td role="cell" data-label="Vehicle type" className="px-4 py-3 font-medium">
                          {slot.vehicleType}
                        </td>
                        <td role="cell" data-label="Physical state" className="px-4 py-3">
                          <span
                            className="rounded px-2 py-0.5 text-xs uppercase font-semibold"
                            style={{ color: hex, backgroundColor: `${hex}1f` }}
                          >
                            {PHYSICAL_LABELS[view.physicalState]}
                          </span>
                        </td>
                        <td role="cell" data-label="Reservation state" className="px-4 py-3">
                          <span
                            className={`rounded px-2 py-0.5 text-xs uppercase font-medium ${
                              view.reservationState
                                ? RESERVATION_TONE[view.reservationState]
                                : "text-[var(--muted)]"
                            }`}
                            style={reservationToneStyle(view.reservationState)}
                          >
                            {reservationLabel}
                          </span>
                        </td>
                        <td role="cell" data-label="Actions" className="px-4 py-3 text-right">
                          <button
                            type="button"
                            className="btn-outline text-xs py-1 px-2.5"
                            onClick={() => setInspectedSlot(slot)}
                          >
                            Inspect
                          </button>
                        </td>
                      </tr>
                    )
                  })
                )}
              </tbody>
            </table>
          </div>
        </div>
      )}

      <details open={initialStatusFilter === "backup" || initialStatusFilter === "maintenance"} className="group rounded-2xl border border-[var(--border)] bg-[var(--card)]">
        <summary className="flex min-h-14 cursor-pointer list-none items-center justify-between gap-3 rounded-2xl px-4 py-3 hover:bg-[var(--raised)] [&::-webkit-details-marker]:hidden">
          <h2 className="text-base font-semibold">Backup Slots &amp; Maintenance</h2>
          <span aria-hidden="true" className="grid size-8 shrink-0 place-items-center rounded-full border border-[var(--border)] text-[var(--muted)] motion-safe:transition-transform group-open:rotate-180">
            <UntitledIcon name="chevron-down" size={16} />
          </span>
        </summary>
        <div className="grid gap-4 border-t border-[var(--border)] p-4">
          <div role="group" aria-label="Slot operations" className="flex flex-wrap gap-2">
            <button type="button" className={slotOperations === "backup" ? "btn-primary" : "btn-outline"} aria-pressed={slotOperations === "backup"} onClick={() => setSlotOperations("backup")}>Backup Slots</button>
            <button type="button" className={slotOperations === "maintenance" ? "btn-primary" : "btn-outline"} aria-pressed={slotOperations === "maintenance"} onClick={() => setSlotOperations("maintenance")}>Maintenance</button>
          </div>
          <div hidden={slotOperations !== "backup"}>
            <SlotManagement key={site.id} siteId={site.id} siteName={site.name} slots={allSlots} slotView={slotView} />
          </div>
          {slotOperations === "maintenance" && <section className="grid gap-3" aria-label="Slots under maintenance">
            <p className="text-sm text-[var(--muted)]">Review bays reported under maintenance. The parking owner manages maintenance schedules.</p>
            {serviceAvailability && serviceAvailability.activeWindows.length > 0 && (
              <section className="grid gap-2 rounded-xl border border-[var(--border)] p-3" aria-label="Owner maintenance schedules">
                <h3 className="text-xs font-semibold uppercase tracking-wide text-[var(--muted)]">Owner maintenance schedules</h3>
                <ul className="grid gap-2">
                  {serviceAvailability.activeWindows.map(window => (
                    <li key={window.id} className="flex flex-wrap items-start justify-between gap-2 rounded-lg border border-[var(--border)] p-2 text-xs">
                      <span className="min-w-0 break-words">
                        <span className="font-semibold text-[var(--fg)]">{new Date(window.start).toLocaleString()}</span>
                        <span className="text-[var(--muted)]"> → {new Date(window.end).toLocaleString()}</span>
                        <span className="block text-[var(--muted)]">
                          {formatMaintenanceScope(
                            window,
                            site.units,
                            site.slots.map(slot => ({ id: slot.id, code: slot.number, unitId: slot.unitId })),
                            formatSlotLabel,
                          )}
                        </span>
                        <span className="block text-[var(--muted)]">{window.reason || "No reason recorded."}</span>
                      </span>
                      <span className={window.enforcementState === "acknowledged" ? "rounded-full border border-[var(--border)] px-2 py-0.5 font-semibold text-[var(--fg)]" : "rounded-full border border-[var(--border)] px-2 py-0.5 text-[var(--muted)]"}>
                        {window.enforcementState === "acknowledged"
                          ? "Enforced"
                          : window.enforcementState === "failed"
                            ? "Enforcement failed"
                            : "Enforcement pending"}
                      </span>
                    </li>
                  ))}
                </ul>
              </section>
            )}
            {maintenanceSlots.length === 0 ? <p className="rounded-xl border border-dashed border-[var(--border)] p-4 text-sm text-[var(--muted)]">No bays are reported under maintenance.</p> :
              <ul className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
                {maintenanceSlots.map(slot => <li key={slot.id}>
                  <button type="button" className="flex w-full flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--border)] p-3 text-left hover:bg-[var(--raised)]"
                    onClick={() => {
                      setSelectedFloor("all")
                      setSelectedZone("all")
                      setVehicleTypeFilter("all")
                      setStatusFilter("maintenance")
                      setSearchQuery("")
                      setInspectedSlot(slot)
                    }}>
                    <span className="min-w-0 break-words text-sm font-semibold">{formatSlotLabel(slot.number)}</span>
                    <ParkingStatus status="maintenance" />
                  </button>
                </li>)}
              </ul>}
          </section>}
        </div>
      </details>

      <SlotInspectionModal key={inspectedLiveSlot?.id ?? "none"} lot={site}
        inspectedSlot={inspectedLiveSlot && inspectedLiveView ? {
          ...inspectedLiveSlot,
          physicalState: inspectedLiveView.physicalState,
          reservationState: inspectedLiveView.reservationState ?? inspectedLiveSlot.reservationState,
        } : null}
        isOutdoor={isOutdoor}
        onClose={() => setInspectedSlot(null)}
        onManualScan={handleManualScan}
      />
    </div>
  )
}
