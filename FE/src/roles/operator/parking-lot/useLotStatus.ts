import { useCallback, useEffect, useMemo, useRef, useState } from "react"
import {
  reservationApi,
  type OperatorSite,
  type OperatorSlot,
  type ParkingSessionHistoryEntry,
} from "../../../lib/operatorApi"
import type { LayoutConnectionState, LayoutSyncOutcome } from "../../../lib/operatorLayoutLive"
import {
  invalidateOperatorGateResources,
  invalidateOperatorParkingSessions,
  reconcileOperatorLayout,
  subscribeOperatorLayout,
  subscribeOperatorParkingSessions,
} from "../../../lib/operatorRealtimeResources"
import type { LotType, SlotStatus } from "../../../lib/types"
import {
  formatSlotLabel,
  isLayoutStale,
  layoutAgeSeconds,
  mapPrivateResourceToSlotAxes,
  mapSlotVisualState,
  resolveLayoutAvailability,
  type OperationalLayoutProjection,
  type PhysicalState,
  type ReservationState,
  type ResolvedLayoutAvailability,
  type SlotVisualState,
  type SlotVisualStateDto,
} from "../../../lib/operationalLayout"

/**
 * Maps a numeric floor selection to the GLB node key used by the 3D model's
 * floor-isolation pass. `"all"` and lot types without a modelled floor layout
 * resolve to `"all"` so nothing is hidden.
 */
export function floorKeyFor(lotType: LotType | undefined | null, floor: number | "all"): string {
  if (floor === "all") return "all"
  if (lotType === "basement") return floor === 1 ? "B1" : floor === 2 ? "B2" : `B${floor}`
  if (lotType === "multi-storey") return floor === 1 ? "G" : floor === 2 ? "L1" : floor === 3 ? "L2" : `L${floor - 1}`
  return "all"
}

/**
 * Kept as the legacy six-value vocabulary so existing callers keep compiling.
 * `LotVisualFilter` adds the fail-closed states used by this screen's legend and
 * filter.
 */
export type SlotStatusFilter =
  | "all"
  | "available"
  | "occupied"
  | "reserved"
  | "backup"
  | "maintenance"

export type LotVisualFilter =
  | SlotStatusFilter
  | "unknown"
  | "unavailable"

type ViewMode = "3d" | "grid" | "list"
/**
 * The data lane attaches the operational snapshot to the operator site. Both
 * `operationalLayout` and `layout` are accepted so this screen keeps working
 * while the data layer and the visual layer land in parallel.
 */
type LayoutAwareSite = OperatorSite & {
  operationalLayout?: OperationalLayoutProjection | null
  layout?: OperationalLayoutProjection | null
}

type AxesAwareSlot = OperatorSlot & {
  physicalState?: PhysicalState | null
  slotCode?: string | null
}

export interface SlotAxes {
  physicalState: PhysicalState
  reservationState: ReservationState | null
}

export interface SlotView extends SlotAxes {
  visualState: SlotVisualState
}

export interface LotCounts {
  available: number
  occupied: number
  reserved: number
  backup: number
  maintenance: number
  unavailable: number
  unknown: number
}

export interface UseLotStatusOptions {
  layout?: OperationalLayoutProjection | null
  /**
   * Snapshot refetch hook. When omitted, reconnect falls back to the app's
   * existing `sp-operator-refresh` data-loading event.
   */
  refreshLayout?: () => Promise<OperationalLayoutProjection | null | void>
  refreshOnResume?: boolean
  connectionState?: LayoutConnectionState
  syncState?: LayoutSyncOutcome | "pending"
  expectedModelAssetRevision?: string | null
  expectedRegisteredMappingRevision?: string | null
}

export type SlotProjectionLookup = (
  slot: OperatorSlot,
) => SlotVisualStateDto | undefined

const RESERVATION_STATES: readonly ReservationState[] = [
  "UNRESERVED",
  "RESERVED",
  "PROTECTED",
  "BACKUP",
]

const LEGACY_STATUS_PHYSICAL: Record<SlotStatus, PhysicalState> = {
  available: "AVAILABLE",
  occupied: "OCCUPIED",
  reserved: "AVAILABLE",
  maintenance: "MAINTENANCE",
  disabled: "UNAVAILABLE",
}

export function resolveLotLayout(
  lot: OperatorSite | null | undefined,
): OperationalLayoutProjection | null {
  if (!lot) return null
  const carrier = lot as LayoutAwareSite
  return carrier.operationalLayout ?? carrier.layout ?? null
}

function legacyPhysicalState(slot: OperatorSlot): PhysicalState {
  if (slot.isPhysicallyOccupied) return "OCCUPIED"

  const operational = (slot.operationalStatus ?? "").toUpperCase()
  if (operational === "MAINTENANCE") return "MAINTENANCE"
  if (operational === "UNKNOWN") return "UNKNOWN"
  if (
    operational === "UNAVAILABLE" ||
    operational === "BLOCKED" ||
    operational === "DISABLED"
  ) {
    return "UNAVAILABLE"
  }

  return LEGACY_STATUS_PHYSICAL[slot.status] ?? "UNKNOWN"
}

function normalizeReservation(
  raw: string | null | undefined,
): ReservationState | null {
  const value = (raw ?? "").trim().toUpperCase()
  if (value === "" || value === "NONE" || value === "UNRESERVED") {
    return "UNRESERVED"
  }
  return RESERVATION_STATES.includes(value as ReservationState)
    ? (value as ReservationState)
    : null
}

/**
 * Keeps the physical and reservation axes separate. The projection wins over
 * legacy fields; a drifted axis value fails closed downstream in
 * {@link slotVisualState}.
 */
export function resolveSlotAxes(
  slot: OperatorSlot,
  projected?: SlotVisualStateDto | null,
): SlotAxes {
  const direct = slot as AxesAwareSlot
  return {
    physicalState: slot.parkingSession ? "OCCUPIED" :
      projected?.physicalState ??
      direct.physicalState ??
      legacyPhysicalState(slot),
    reservationState: normalizeReservation(
      projected?.reservationState ?? slot.reservationState,
    ),
  }
}

export function slotVisualState(axes: SlotAxes): SlotVisualState {
  return mapSlotVisualState({
    physicalState: axes.physicalState,
    reservationState: axes.reservationState as ReservationState,
  })
}

/**
 * The existing `Record<..., predicate>` filter pattern, extended with the two
 * new axes. `backup` stays on the reservation axis; `unknown` finds fail-closed
 * bays so operators can inspect them.
 */
export function createStatusFilterPredicates(
  projectedFor: SlotProjectionLookup,
): Record<Exclude<LotVisualFilter, "all">, (slot: OperatorSlot) => boolean> {
  const axesOf = (slot: OperatorSlot) => resolveSlotAxes(slot, projectedFor(slot))

  return {
    available: (slot) => slotVisualState(axesOf(slot)) === "available",
    occupied: (slot) => axesOf(slot).physicalState === "OCCUPIED",
    reserved: (slot) => {
      const reservation = axesOf(slot).reservationState
      return reservation === "RESERVED" || reservation === "PROTECTED"
    },
    backup: (slot) => axesOf(slot).reservationState === "BACKUP",
    maintenance: (slot) => axesOf(slot).physicalState === "MAINTENANCE",
    unknown: (slot) => slotVisualState(axesOf(slot)) === "unknown",
    unavailable: (slot) => axesOf(slot).physicalState === "UNAVAILABLE",
  }
}

export function resolveOperatorSlotView(
  slot: OperatorSlot,
  projected?: SlotVisualStateDto,
): SlotView {
  const axes = resolveSlotAxes(slot, projected)
  return { ...axes, visualState: slotVisualState(axes) }
}

export interface OperatorFreshnessEvaluation {
  isStale: boolean
  isSourceStale: boolean
  isSyncFailed: boolean
  isMalformedMetadata: boolean
  isAgeStale: boolean
  isHealthyIdleLive: boolean
  staleAgeSeconds: number | null
}

export interface EvaluateOperatorFreshnessOptions {
  connectionState?: LayoutConnectionState
  syncState?: LayoutSyncOutcome | "pending"
  refreshFailed?: boolean
  now?: number
}

export function evaluateOperatorFreshness(
  freshness: Pick<OperationalLayoutProjection, "generatedAt" | "isFresh" | "stalenessThresholdSeconds"> | null | undefined,
  options: EvaluateOperatorFreshnessOptions = {},
): OperatorFreshnessEvaluation {
  const now = options.now ?? Date.now()
  const isSyncFailed = Boolean(options.refreshFailed || options.syncState === "error" || options.syncState === "stale")

  if (!freshness) {
    return {
      isStale: isSyncFailed,
      isSourceStale: false,
      isSyncFailed,
      isMalformedMetadata: false,
      isAgeStale: false,
      isHealthyIdleLive: false,
      staleAgeSeconds: null,
    }
  }

  const threshold = freshness.stalenessThresholdSeconds
  const isInvalidThreshold = typeof threshold !== "number" || !Number.isFinite(threshold) || threshold <= 0
  const parsedGeneratedAt = Date.parse(freshness.generatedAt)
  const isInvalidTimestamp = Number.isNaN(parsedGeneratedAt)
  const isMalformedMetadata = isInvalidThreshold || isInvalidTimestamp

  const isSourceStale = freshness.isFresh !== true
  const staleAgeSeconds = isInvalidTimestamp ? null : Math.max(0, Math.round((now - parsedGeneratedAt) / 1000))
  const isElapsedAge = !isMalformedMetadata && (now - parsedGeneratedAt > (threshold as number) * 1000)

  const isHealthyIdleLive =
    options.connectionState === "connected" &&
    options.syncState === "synced" &&
    freshness.isFresh === true &&
    !isMalformedMetadata &&
    !isSyncFailed

  const isAgeStale = isElapsedAge || isMalformedMetadata
  const isStale = isSyncFailed || isSourceStale || isMalformedMetadata || (isElapsedAge && !isHealthyIdleLive)

  return {
    isStale,
    isSourceStale,
    isSyncFailed,
    isMalformedMetadata,
    isAgeStale,
    isHealthyIdleLive,
    staleAgeSeconds,
  }
}

export function useLotStatus(
  lot: OperatorSite | null,
  initialSlotCode = "",
  initialStatusFilter: LotVisualFilter = "all",
  options: UseLotStatusOptions = {},
) {
  const [viewMode, setViewMode] = useState<ViewMode>("3d")
  const [selectedFloor, setSelectedFloor] = useState<number | "all">(1)
  const [selectedZone, setSelectedZone] = useState<string>("all")
  const [vehicleTypeFilter, setVehicleTypeFilter] = useState<"all" | "car" | "motorcycle">("all")
  const [statusFilter, setStatusFilter] = useState(initialStatusFilter)
  const [searchQuery, setSearchQuery] = useState(initialSlotCode)
  const [inspectedSlot, setInspectedSlot] = useState<OperatorSlot | null>(null)
  const [threeError, setThreeError] = useState(false)
  const [now, setNow] = useState(() => Date.now())
  const [refreshing, setRefreshing] = useState(false)
  const [refreshFailed, setRefreshFailed] = useState(false)
  const [sessions, setSessions] = useState<ParkingSessionHistoryEntry[]>([])
  const scanning = useRef(false)
  const [isScanning, setIsScanning] = useState(false)
  const [scanError, setScanError] = useState("")
  const [lastScanAt, setLastScanAt] = useState<number | null>(null)

  // Keep the last known site and snapshot so a failed reconnect refetch never
  // blanks the screen or falls back to fixture data.
  const lastLotRef = useRef<OperatorSite | null>(lot)
  if (lot) lastLotRef.current = lot
  const site = lot ?? lastLotRef.current

  const lastLayoutRef = useRef<OperationalLayoutProjection | null>(null)
  const siteLayout = resolveLotLayout(site)
  const [fetchedLayout, setFetchedLayout] = useState<OperationalLayoutProjection | null>(null)
  const propLayout = useMemo(
    () => {
      if (options.layout) return options.layout
      if (fetchedLayout && siteLayout) {
        const fetchedTime = Date.parse(fetchedLayout.generatedAt) || 0
        const siteTime = Date.parse(siteLayout.generatedAt) || 0
        return fetchedTime >= siteTime ? fetchedLayout : siteLayout
      }
      return fetchedLayout ?? siteLayout ?? null
    },
    [options.layout, siteLayout, fetchedLayout],
  )
  useEffect(() => {
    if (propLayout) lastLayoutRef.current = propLayout
  }, [propLayout])

  const layout = propLayout ?? lastLayoutRef.current
  // A projection only describes the site it was generated for. Switching sites
  // must never borrow the previous site's freshness or slot states.
  const activeLayout =
    layout && site && layout.siteId === site.id ? layout : null

  useEffect(() => {
    const id = window.setInterval(() => setNow(Date.now()), 5000)
    return () => window.clearInterval(id)
  }, [])

  const previousSiteIdRef = useRef(site?.id)
  useEffect(() => {
    if (previousSiteIdRef.current === site?.id) return
    previousSiteIdRef.current = site?.id
    setLastScanAt(null)
    setScanError("")
    lastLayoutRef.current = null
    setFetchedLayout(null)
    setRefreshFailed(false)
    // A floor/zone selection is site-scoped: never carry it across a site switch.
    setSelectedFloor(1)
    setSelectedZone("all")
  }, [site?.id])

  useEffect(() => {
    if (options.layout || !site?.id) return
    let active = true
    const unsubscribe = subscribeOperatorLayout(site.id, (snapshot) => {
      if (!active) return
      if (snapshot.lastOutcome === "error") {
        setRefreshFailed(true)
        setNow(Date.now())
        return
      }
      const nextLayout = resolveLotLayout(snapshot.data)
      if (nextLayout) {
        setFetchedLayout(nextLayout)
        lastLayoutRef.current = nextLayout
        if (snapshot.lastOutcome === "synced") {
          setRefreshFailed(false)
        }
        setNow(Date.now())
      }
    })
    return () => {
      active = false
      unsubscribe()
    }
  }, [options.layout, site?.id])

  const refreshLayoutRef = useRef(options.refreshLayout)
  refreshLayoutRef.current = options.refreshLayout
  const refreshInFlightRef = useRef(false)

  const refreshLayout = useCallback(async () => {
    if (refreshInFlightRef.current) return
    refreshInFlightRef.current = true
    setRefreshing(true)
    try {
      const run = refreshLayoutRef.current
      if (run) {
        const next = await run()
        if (next) {
          setFetchedLayout(next)
          lastLayoutRef.current = next
        }
      } else if (site) {
        const snapshot = await reconcileOperatorLayout(site.id, "mutation", { force: true })
        if (snapshot.lastOutcome === "error") {
          throw snapshot.lastError instanceof Error
            ? snapshot.lastError
            : new Error("Failed to refresh parking layout.")
        }
        const projection = resolveLotLayout(snapshot.data)
        if (projection) {
          setFetchedLayout(projection)
          lastLayoutRef.current = projection
        }
      }
      setRefreshFailed(false)
    } catch {
      setRefreshFailed(true)
    } finally {
      refreshInFlightRef.current = false
      setRefreshing(false)
      setNow(Date.now())
    }
  }, [site])

  useEffect(() => {
    if (options.refreshOnResume === false) return
    const onOnline = () => {
      void refreshLayout()
    }
    const onVisibilityChange = () => {
      if (document.visibilityState === "visible") void refreshLayout()
    }

    window.addEventListener("online", onOnline)
    document.addEventListener("visibilitychange", onVisibilityChange)

    return () => {
      window.removeEventListener("online", onOnline)
      document.removeEventListener("visibilitychange", onVisibilityChange)
    }
  }, [refreshLayout, options.refreshOnResume])

  const isOutdoor = (site?.floors ?? 1) <= 1
  const availableZones = useMemo(() => {
    if (!site) return []
    return site.units.filter((unit) => unit.type === "ZONE")
      .filter((zone) => {
        const parent = site.units.find((unit) => unit.id === zone.parentId)
        const floor = parent?.type === "FLOOR"
          ? site.units.filter((unit) => unit.type === "FLOOR").findIndex((unit) => unit.id === parent.id) + 1
          : 1
        return isOutdoor || selectedFloor === "all" || floor === selectedFloor
      })
  }, [site, isOutdoor, selectedFloor])

  const siteId = site?.id
  useEffect(() => {
    if (!siteId) return
    const unsubscribe = subscribeOperatorParkingSessions(siteId, (snapshot) => {
      if (snapshot.lastOutcome === "synced" && snapshot.data) setSessions(snapshot.data)
    })
    invalidateOperatorParkingSessions(siteId, "initial")
    return unsubscribe
  }, [siteId])

  // Keep the floor filter valid for multi-floor sites: if the selected floor
  // exceeds the current site's floor count, reset rather than showing 0 slots.
  useEffect(() => {
    if (isOutdoor || selectedFloor === "all" || !site) return
    if (selectedFloor >= 1 && selectedFloor <= site.floors) return
    setSelectedFloor(site.floors >= 1 ? 1 : "all")
  }, [isOutdoor, selectedFloor, site])

  // Keep the zone filter valid for the current site/floor: if the selected zone
  // is no longer offered, fall back to "all" instead of showing zero slots.
  useEffect(() => {
    if (selectedZone === "all") return
    if (availableZones.some((zone) => zone.id === selectedZone)) return
    setSelectedZone("all")
  }, [availableZones, selectedZone])

  const scanSlots = useCallback(async () => {
    if (!siteId || scanning.current) return
    scanning.current = true
    setIsScanning(true)
    setScanError("")
    try {
      const rows = await reservationApi.listParkingSessions(siteId)
      const target = rows.filter(s => s.siteId === siteId && s.status === "ACTIVE" && !s.exitTime &&
        s.vehicleType === "CAR" && !s.currentSlotId && !s.locationScannedAt && !s.currentSpatialUnitId && s.normalizedPlate)
        .sort((a, b) => Date.parse(a.entryTime) - Date.parse(b.entryTime) ||
          Date.parse(a.createdAt) - Date.parse(b.createdAt) || a.id.localeCompare(b.id))[0]
      if (!target) throw new Error("No unlocated car is waiting for Scan.")
      const committed = await reservationApi.scanParkingSession(siteId, target.id)
      if (previousSiteIdRef.current !== siteId) return
      setSessions(rows.map(s => s.id === committed.id ? committed : s))
      setLastScanAt(Date.now())
      invalidateOperatorGateResources(siteId, "mutation", { includeLayout: false })
      await refreshLayout()
    } catch (error) {
      if (previousSiteIdRef.current === siteId)
        setScanError(error instanceof Error ? error.message : "Could not scan the parking session.")
    } finally {
      scanning.current = false
      setIsScanning(false)
    }
  }, [siteId, refreshLayout])

  const allSlots = useMemo<OperatorSlot[]>(() => {
    const bySlot = new Map(sessions.filter(s => s.siteId === siteId && !s.exitTime && s.currentSlotId)
      .map(s => [s.currentSlotId, s]))
    return (site?.slots ?? []).map(slot => {
      const session = bySlot.get(slot.id)
      if (!session) return slot
      return { ...slot, status: "occupied", physicalState: "OCCUPIED", isPhysicallyOccupied: true,
        isBookable: false, parkingSession: session }
    })
  }, [site, siteId, sessions])

  const projectionSlots = useMemo(() => {
    const map = new Map<string, SlotVisualStateDto>()
    for (const slot of activeLayout?.slots ?? []) {
      // Strict registered SlotId join only — never join by display label, index, or GLB filename.
      if (slot.slotId) map.set(slot.slotId, slot)
    }
    return map
  }, [activeLayout])

  const projectedFor = useCallback<SlotProjectionLookup>((slot) => {
    return projectionSlots.get(slot.id)
  }, [projectionSlots])

  const availabilitySummary = useMemo<ResolvedLayoutAvailability | null>(
    () =>
      resolveLayoutAvailability(activeLayout, {
        expectedModelAssetRevision:
          options.expectedModelAssetRevision ?? site?.modelAssetRevision ?? null,
        expectedRegisteredMappingRevision:
          options.expectedRegisteredMappingRevision ?? site?.registeredMappingRevision ?? null,
      }),
    [
      activeLayout,
      options.expectedModelAssetRevision,
      options.expectedRegisteredMappingRevision,
      site?.modelAssetRevision,
      site?.registeredMappingRevision,
    ],
  )


  const slotView = useCallback((slot: OperatorSlot): SlotView => {
    const projected = projectedFor(slot)
    if (slot.parkingSession) return resolveOperatorSlotView(slot, projected)
    if (availabilitySummary) {
      if (availabilitySummary.isNeutral) {
        const structural = projected?.physicalState ?? slot.physicalState
        if (structural === "MAINTENANCE") {
          return {
            physicalState: "MAINTENANCE",
            reservationState: null,
            visualState: "maintenance",
          }
        }
        if (structural === "UNAVAILABLE") {
          return {
            physicalState: "UNAVAILABLE",
            reservationState: null,
            visualState: "unavailable",
          }
        }
        return {
          physicalState: "UNKNOWN",
          reservationState: null,
          visualState: "unknown",
        }
      }
      const resource = availabilitySummary.resourcesBySlotId.get(slot.id)
      const axes = mapPrivateResourceToSlotAxes(
        resource,
        projected?.physicalState ?? slot.physicalState,
      )
      return axes
    }
    return resolveOperatorSlotView(slot, projected)
  }, [availabilitySummary, projectedFor])

  const STATUS_FILTER_PREDICATES = useMemo<Record<Exclude<LotVisualFilter, "all">, (slot: OperatorSlot) => boolean>>(
    () => {
      if (!availabilitySummary) return createStatusFilterPredicates(projectedFor)
      return {
        available: (slot) => slotView(slot).visualState === "available",
        occupied: (slot) => slotView(slot).physicalState === "OCCUPIED",
        reserved: (slot) => {
          const reservation = slotView(slot).reservationState
          return reservation === "RESERVED" || reservation === "PROTECTED"
        },
        backup: (slot) => slotView(slot).reservationState === "BACKUP",
        maintenance: (slot) => slotView(slot).physicalState === "MAINTENANCE",
        unknown: (slot) => slotView(slot).visualState === "unknown",
        unavailable: (slot) => slotView(slot).physicalState === "UNAVAILABLE",
      }
    },
    [availabilitySummary, projectedFor, slotView],
  )

  const filteredSlots = useMemo(() => allSlots.filter((slot) => {
    if (!isOutdoor && selectedFloor !== "all" && slot.floor !== selectedFloor) return false
    if (selectedZone !== "all") {
      let unit = site?.units.find((item) => item.id === slot.unitId)
      while (unit && unit.id !== selectedZone) {
        unit = unit.parentId ? site?.units.find((item) => item.id === unit?.parentId) : undefined
      }
      if (!unit) return false
    }

    const isMoto = slot.vehicleType.toLowerCase().includes("motorcycle")
    if (vehicleTypeFilter === "car" && isMoto) return false
    if (vehicleTypeFilter === "motorcycle" && !isMoto) return false
    if (statusFilter !== "all" && !STATUS_FILTER_PREDICATES[statusFilter]?.(slot)) return false
    if (searchQuery.trim()) {
      const query = searchQuery.trim().toLowerCase()
      const rawMatch = slot.number.toLowerCase().includes(query)
      const labelMatch = formatSlotLabel(slot.number).toLowerCase().includes(query)
      if (!rawMatch && !labelMatch) return false
    }
    return true
  }), [allSlots, isOutdoor, selectedFloor, selectedZone, vehicleTypeFilter, statusFilter, searchQuery, site, STATUS_FILTER_PREDICATES])

  const counts = useMemo<LotCounts>(() => {
    const next: LotCounts = {
      available: 0,
      occupied: 0,
      reserved: 0,
      backup: 0,
      maintenance: 0,
      unavailable: 0,
      unknown: 0,
    }

    for (const slot of allSlots) {
      const view = slotView(slot)
      if (view.visualState === "available") next.available += 1
      if (view.physicalState === "OCCUPIED") next.occupied += 1
      if (view.reservationState === "RESERVED" || view.reservationState === "PROTECTED") next.reserved += 1
      // BACKUP is counted on the reservation axis, so an occupied bay that is
      // also held as backup is both `occupied` and `backup`.
      if (view.reservationState === "BACKUP") next.backup += 1
      if (view.physicalState === "MAINTENANCE") next.maintenance += 1
      if (view.physicalState === "UNAVAILABLE") next.unavailable += 1
      if (view.physicalState === "UNKNOWN" || view.visualState === "unknown") next.unknown += 1
    }

    return next
  }, [allSlots, slotView])

  // Freshness must come from the same response that produced the slot axes. The
  // operator path attaches the projection's triple to `site.freshness`; the owner
  // path uses the legacy aggregate, which carries no freshness triple, so treat
  // that as unknown: never dim, never show the stale banner, never claim fresh.
  const freshness = activeLayout ?? site?.freshness ?? null
  const freshnessEval = evaluateOperatorFreshness(freshness, {
    connectionState: options.connectionState,
    syncState: options.syncState,
    refreshFailed,
    now,
  })
  const { isStale, staleAgeSeconds } = freshnessEval

  return {
    viewMode, setViewMode, selectedFloor, setSelectedFloor, selectedZone, setSelectedZone,
    vehicleTypeFilter, setVehicleTypeFilter, statusFilter, setStatusFilter, searchQuery, setSearchQuery,
    inspectedSlot, setInspectedSlot, threeError, setThreeError, isOutdoor, availableZones,
    site, allSlots, filteredSlots, counts, slotView, layout: activeLayout,
    availabilitySummary,
    serviceAvailability: fetchedLayout?.serviceAvailability ?? site?.serviceAvailability ?? null,
    isStale, staleAgeSeconds, isRefreshing: refreshing, refreshFailed, refreshLayout,
    scanSlots, isScanning, lastScanAt, scanError,
  }
}
