import { request } from "./authApi"
import { operatorCheckoutReturnUrls } from "./operatorCheckoutReturn"
import { store } from "./store"
import { loadOwnerModelUrl } from "./3d/ownerModelStorage"
import {
  operatorsApi,
  parkingApi,
  type Structure,
  type Unit,
} from "./parkingApi"
import {
  isSlotBookable,
  mapPrivateResourceToSlotAxes,
  resolveLayoutAvailability,
} from "./operationalLayout"
import {
  ALLOWED_PARKING_MODELS,
  PARKING_MODEL_ASSET_REVISIONS,
  inferLotType,
} from "./3d/parking3DConfig"
import type {
  OperationalLayoutProjection,
  OperationalServiceAvailability,
  PhysicalState,
  ReservationState,
} from "./operationalLayout"
import type {
  AppNotification,
  Booking,
  BookingStatus,
  LotType,
  PaymentMethod,
  PaymentStatus,
  ParkingSlot,
  SlotStatus,
  SupportTicket,
  User,
} from "./types"

type Response<T> = { success: boolean; data: T }

const reservationServer = (
  import.meta.env.VITE_RESERVATION_API_BASE_URL ?? "http://localhost:5055"
).replace(/\/$/, "")

const parkingServer = (
  import.meta.env.VITE_PARKING_API_BASE_URL ?? "http://localhost:5045"
).replace(/\/$/, "")

const paymentServer = (
  import.meta.env.VITE_PAYMENT_API_BASE_URL ?? "http://localhost:5065"
).replace(/\/$/, "")

export interface OperatorSlot extends ParkingSlot {
  unitId: string
  vehicleType: string
  /** Legacy presentation string kept for existing consumers; `physicalState` is authoritative. */
  operationalStatus: string
  isPhysicallyOccupied: boolean
  /** Normalised reservation axis: legacy `null`/`NONE` becomes `UNRESERVED`. */
  reservationState: ReservationState
  physicalState: PhysicalState
  isBookable: boolean
  demoPlate?: string
  demoImageUrl?: string
  demoCheckedInAt?: string
  demoSession?: DemoSlotSession
}

export interface DemoSlotSession {
  id: string
  reservationId?: string | null
  originalPlate: string
  normalizedPlate: string
  vehicleType: string
  ticketReference: string
  entryTime: string
  exitTime: string | null
  status: string
  entryImageUrl: string | null
  exitImageUrl: string | null
}

/**
 * Physical axis -> derived `ParkingSlot.status` presentation value. UNKNOWN and
 * UNAVAILABLE fail closed to `disabled`, never `available`.
 */
const PHYSICAL_SLOT_STATUS: Record<PhysicalState, SlotStatus> = {
  AVAILABLE: "available",
  OCCUPIED: "occupied",
  UNKNOWN: "disabled",
  MAINTENANCE: "maintenance",
  UNAVAILABLE: "disabled",
}

/** Reservation overlay, applied only when the physical axis is AVAILABLE. */
const RESERVATION_SLOT_STATUS: Record<ReservationState, SlotStatus> = {
  UNRESERVED: "available",
  RESERVED: "reserved",
  PROTECTED: "reserved",
  BACKUP: "reserved",
}

const LEGACY_OPERATIONAL_STATUS: Record<PhysicalState, string> = {
  AVAILABLE: "OPERATIONAL",
  OCCUPIED: "OPERATIONAL",
  UNKNOWN: "UNKNOWN",
  MAINTENANCE: "MAINTENANCE",
  UNAVAILABLE: "UNAVAILABLE",
}

/** Derived presentation status; unknown axis values fail closed to `disabled`. */
function derivedSlotStatus(
  physicalState: PhysicalState,
  reservationState: ReservationState,
): SlotStatus {
  const physical = PHYSICAL_SLOT_STATUS[physicalState]
  if (physical !== "available") return physical || "disabled"
  return RESERVATION_SLOT_STATUS[reservationState] || "disabled"
}

/** Explicit normalisation: legacy `null`/`NONE`/empty means UNRESERVED. */
function normalizeReservationState(raw: string | null | undefined): ReservationState {
  const value = (raw ?? "").trim().toUpperCase()
  if (value === "" || value === "NONE" || value === "UNRESERVED") return "UNRESERVED"
  if (value === "RESERVED") return "RESERVED"
  if (value === "PROTECTED") return "PROTECTED"
  if (value === "BACKUP") return "BACKUP"
  // Unknown legacy values stay non-bookable instead of looking unreserved.
  return "RESERVED"
}

function physicalStateFromLegacy(slot: Structure["slots"][number]): PhysicalState {
  if (slot.isPhysicallyOccupied) return "OCCUPIED"
  const operational = (slot.operationalStatus ?? "").toUpperCase()
  if (operational === "OPERATIONAL") return "AVAILABLE"
  if (operational === "MAINTENANCE") return "MAINTENANCE"
  if (operational === "UNAVAILABLE" || operational === "DISABLED" || operational === "BLOCKED")
    return "UNAVAILABLE"
  return "UNKNOWN"
}

export interface OperatorSite {
  id: string
  tenantId: string
  code: string
  name: string
  address: string
  latitude: number | null
  longitude: number | null
  isActive: boolean
  totalSlots: number
  floors: number
  configuredBackupCount: number
  /**
   * Server freshness triple from the operational-layout projection. `null` on
   * the legacy owner aggregate, which carries no freshness metadata, so callers
   * must treat it as unknown rather than fresh.
   */
  freshness?: {
    generatedAt: string
    isFresh: boolean
    stalenessThresholdSeconds: number
  } | null
  modelUrl?: string
  modelFileName?: string
  modelAssetRevision?: string | null
  registeredMappingRevision?: string | null
  lotType?: LotType
  operationalLayout?: OperationalLayoutProjection | null
  layout?: OperationalLayoutProjection | null
  /** Read-only service availability projected by the backend for this site. */
  serviceAvailability?: OperationalServiceAvailability | null
  slots: OperatorSlot[]
  units: Structure["units"]
}

export interface GateReservation {
  id: string
  accountId: string
  siteId: string
  siteName: string
  slotId: string | null
  slotNumber: string
  licensePlate: string
  status: BookingStatus
  paymentStatus: PaymentStatus | null
  paymentMethod: string | null
  amount: number | null
  startTime: string
  endTime: string
  entryTime: string | null
  exitTime: string | null
  entryImageUrl: string | null
  exitImageUrl: string | null
  createdAt: string
}

export interface WalkInParkingSession {
  id: string
  siteId: string
  slotId: string | null
  slotNumber: string | null
  licensePlate: string
  vehicleType: string
  entryTime: string
  exitTime: string | null
  entryImageUrl: string | null
  exitImageUrl: string | null
}

export interface ParkingSessionHistoryEntry {
  id: string
  reservationId: string | null
  tenantId: string
  siteId: string
  accessItemId: string | null
  accountId: string | null
  currentSlotId: string | null
  slotNumber: string | null
  originalPlate: string | null
  normalizedPlate: string | null
  vehicleType: string
  ticketReference: string | null
  entryTime: string
  entryImageUrl: string | null
  exitTime: string | null
  exitImageUrl: string | null
  status: string
  version: number
  createdAt: string
  locationScannedAt?: string | null
}

export interface OperatorIncident {
  id: string
  siteId: string
  type: string
  details: string
  status: "reported" | "resolved"
  actorId: string
  createdAt: string
}

export interface OperatorAuditEvent {
  id: string
  actorId: string | null
  actorRole: string
  action: string
  details: string
  timestamp: string
}

export type EmergencyRestrictionMode = "EMERGENCY" | "FORCED_MAINTENANCE"

export type EmergencyRestrictionScope = "SITE" | "UNIT" | "SLOT"

export interface EmergencyRestriction {
  id: string
  tenantId: string
  siteId: string
  mode: EmergencyRestrictionMode
  scope: EmergencyRestrictionScope
  unitId: string | null
  slotId: string | null
  affectedSlotIds: string[]
  reason: string
  effectiveFrom: string
  effectiveUntil: string | null
  createdBy: string
  createdAt: string
  releasedAt: string | null
  releasedBy: string | null
}

export interface CreateEmergencyRestrictionInput {
  mode: EmergencyRestrictionMode
  scope: EmergencyRestrictionScope
  unitId?: string | null
  slotId?: string | null
  reason: string
  effectiveUntil?: string | null
}

function siteFromStructure(structure: Structure): OperatorSite {
  const ownerModel = store.getLots().find(lot => lot.id === structure.site.id)
  const floorUnits = structure.units.filter((unit) => unit.type === "FLOOR")
  const unitsById = new Map(structure.units.map((unit) => [unit.id, unit]))
  const floorNumbers = new Map(floorUnits.map((unit, index) => [unit.id, index + 1]))

  function floorFor(unitId: string) {
    let unit = unitsById.get(unitId)
    while (unit) {
      const floor = floorNumbers.get(unit.id)
      if (floor) return floor
      unit = unit.parentId ? unitsById.get(unit.parentId) : undefined
    }
    return 1
  }

  return {
    id: structure.site.id,
    tenantId: structure.site.tenantId,
    code: structure.site.code,
    name: structure.site.name,
    modelUrl: ownerModel?.modelUrl?.startsWith("blob:") ? undefined : ownerModel?.modelUrl,
    modelFileName: ownerModel?.modelFileName,
    address: structure.site.address,
    latitude: structure.site.latitude,
    longitude: structure.site.longitude,
    isActive: structure.site.isActive,
    totalSlots: structure.slots.length,
    floors: floorUnits.length,
    configuredBackupCount: structure.capacityViews.find((view) => view.unitId === null)?.configuredBackup ?? 0,
    // The legacy aggregate has no freshness triple; never fabricate one.
    freshness: null,
    units: structure.units,
    slots: structure.slots.map((slot) => {
      const physicalState = physicalStateFromLegacy(slot)
      const reservationState = normalizeReservationState(slot.reservationState)

      return {
        id: slot.id,
        unitId: slot.unitId,
        number: slot.code,
        floor: floorFor(slot.unitId),
        status: derivedSlotStatus(physicalState, reservationState),
        vehicleType: slot.vehicleType,
        operationalStatus: slot.operationalStatus,
        isPhysicallyOccupied: physicalState === "OCCUPIED",
        reservationState,
        physicalState,
        isBookable: isSlotBookable({ physicalState, reservationState }),
      }
    }),
  }
}

/**
 * Maps the authoritative operational-layout projection into the existing
 * `OperatorSite`/`OperatorSlot` shape used by the operator screens. The two
 * contract axes are preserved; `status` is only a derived presentation value.
 *
 * The projection does not carry site address/latitude/longitude/isActive, so
 * those legacy display-only fields are left neutral here. Operators cannot read
 * `GET /api/parking-lots`, so we intentionally do not make an extra call for them.
 * The projection's freshness triple is carried through so the screen never has to
 * fetch a second response just to decide staleness.
 */
export function siteFromOperationalLayout(
  projection: OperationalLayoutProjection,
  tenantId: string,
): OperatorSite {
  const floorById = new Map(projection.floors.map((floor) => [floor.floorId, floor]))
  const floorIndex = new Map(projection.floors.map((floor, index) => [floor.floorId, index + 1]))
  const units: Unit[] = projection.floors.map((floor) => ({
    id: floor.floorId,
    parentId: null,
    name: floor.name,
    type: "FLOOR",
    maxCapacity: floor.maxCapacity,
  }))
  const zoneUnitIds = new Map<string, string>()

  for (const slot of projection.slots) {
    if (!slot.zoneCode) continue
    const key = `${slot.floorId}:${slot.zoneCode}`
    if (zoneUnitIds.has(key)) continue
    const id = `zone:${key}`
    zoneUnitIds.set(key, id)
    units.push({
      id,
      parentId: slot.floorId,
      name: slot.zoneCode,
      type: "ZONE",
      maxCapacity: 0,
    })
  }

  const inferredType = inferLotType({
    name: projection.siteName,
    floors: projection.floors.length,
    slots: projection.slots.map((s) => ({ slotCode: s.slotCode })),
    units,
  })

  const modelFileName = ALLOWED_PARKING_MODELS[inferredType]?.fileName
  const expectedModelAssetRevision = modelFileName
    ? PARKING_MODEL_ASSET_REVISIONS?.[modelFileName] ?? null
    : null
  const resolvedAvailability = resolveLayoutAvailability(projection, {
    expectedModelAssetRevision,
  })

  return {
    id: projection.siteId,
    tenantId,
    code: projection.siteCode,
    name: projection.siteName,
    address: "",
    latitude: null,
    longitude: null,
    isActive: true,
    totalSlots: projection.slots.length,
    floors: projection.floors.length,
    configuredBackupCount: projection.slots.filter(
      (slot) => slot.reservationState === "BACKUP",
    ).length,
    freshness: {
      generatedAt: projection.generatedAt,
      isFresh: projection.isFresh,
      stalenessThresholdSeconds: projection.stalenessThresholdSeconds,
    },
    lotType: inferredType,
    operationalLayout: projection,
    layout: projection,
    serviceAvailability: projection.serviceAvailability ?? null,
    modelUrl: ALLOWED_PARKING_MODELS[inferredType]?.path,
    modelFileName,
    modelAssetRevision:
      expectedModelAssetRevision ??
      projection.privateAvailability?.binding?.modelAssetRevision ??
      null,
    registeredMappingRevision:
      projection.privateAvailability?.binding?.registeredMappingRevision ?? null,
    units,
    slots: projection.slots.map((slot) => {
      const floor = floorById.get(slot.floorId)
      const zoneId = slot.zoneCode
        ? zoneUnitIds.get(`${slot.floorId}:${slot.zoneCode}`)
        : undefined

      if (resolvedAvailability) {
        if (resolvedAvailability.isNeutral) {
          const neutralPhysical: PhysicalState =
            slot.physicalState === "MAINTENANCE" || slot.physicalState === "UNAVAILABLE"
              ? slot.physicalState
              : "UNKNOWN"
          return {
            id: slot.slotId,
            unitId: zoneId ?? slot.floorId,
            number: slot.slotCode,
            floor: floor?.level ?? floorIndex.get(slot.floorId) ?? 1,
            status: neutralPhysical === "MAINTENANCE" ? "maintenance" : "disabled",
            vehicleType: slot.supportedVehicleType,
            operationalStatus: neutralPhysical,
            isPhysicallyOccupied: false,
            reservationState: "UNRESERVED",
            physicalState: neutralPhysical,
            isBookable: false,
          }
        }

        // Strict SlotId join only — never join by slotCode, array index, or GLB filename.
        const resource = resolvedAvailability.resourcesBySlotId.get(slot.slotId)
        const axes = mapPrivateResourceToSlotAxes(resource, slot.physicalState)
        const reservationState = axes.reservationState ?? "UNRESERVED"

        return {
          id: slot.slotId,
          unitId: zoneId ?? slot.floorId,
          number: slot.slotCode,
          floor: floor?.level ?? floorIndex.get(slot.floorId) ?? 1,
          status: derivedSlotStatus(axes.physicalState, reservationState),
          vehicleType: slot.supportedVehicleType,
          operationalStatus: LEGACY_OPERATIONAL_STATUS[axes.physicalState] || "UNKNOWN",
          isPhysicallyOccupied: axes.physicalState === "OCCUPIED",
          reservationState,
          physicalState: axes.physicalState,
          isBookable: resource?.calculation?.generallyAvailable === true,
        }
      }

      return {
        id: slot.slotId,
        unitId: zoneId ?? slot.floorId,
        number: slot.slotCode,
        floor: floor?.level ?? floorIndex.get(slot.floorId) ?? 1,
        status: derivedSlotStatus(slot.physicalState, slot.reservationState),
        vehicleType: slot.supportedVehicleType,
        operationalStatus: LEGACY_OPERATIONAL_STATUS[slot.physicalState] || "UNKNOWN",
        isPhysicallyOccupied: slot.physicalState === "OCCUPIED",
        reservationState: slot.reservationState,
        physicalState: slot.physicalState,
        isBookable: isSlotBookable(slot),
      }
    }),
  }
}

function isStructureBusy(error: unknown): boolean {
  if (!error || typeof error !== "object") return false
  const response = error as { status?: number; code?: string; message?: string }
  return response.status === 409 &&
    (response.code === "STRUCTURE_BUSY" || response.message === "Another request is managing this site.")
}

async function readOperatorLayout<T>(read: () => Promise<T>): Promise<T> {
  for (let attempt = 0; attempt < 3; attempt++) {
    try {
      return await read()
    } catch (error) {
      if (!isStructureBusy(error)) throw error
      if (attempt === 2) {
        throw new Error("This parking site is temporarily busy. Please refresh in a moment.")
      }
      await new Promise<void>((resolve) => setTimeout(resolve, 300 * (attempt + 1)))
    }
  }
  throw new Error("Could not load the parking site.")
}

const operatorSiteLoads = new Map<string, Promise<OperatorSite[]>>()

export function loadOperatorSites(user: User | null): Promise<OperatorSite[]> {
  if (!user) return Promise.resolve([])
  if (user.role !== "operator") return fetchOperatorSites(user)

  const pending = operatorSiteLoads.get(user.id)
  if (pending) return pending

  const load = fetchOperatorSites(user).finally(() => {
    if (operatorSiteLoads.get(user.id) === load) operatorSiteLoads.delete(user.id)
  })
  operatorSiteLoads.set(user.id, load)
  return load
}

async function fetchOperatorSites(user: User): Promise<OperatorSite[]> {
  if (user.role === "owner") {
    const sites = await parkingApi.list()
    const siteById = new Map(sites.map((site) => [site.id, site]))
    const projections = await Promise.all(
      sites.map((site) => parkingApi.operationalLayout(site.id)),
    )
    return Promise.all(projections.map(async (projection, index) => {
      const siteMeta = siteById.get(sites[index].id)
      const site = siteFromOperationalLayout(projection, siteMeta?.tenantId ?? "")
      const merged: OperatorSite = {
        ...site,
        address: siteMeta?.address ?? site.address,
        latitude: siteMeta?.latitude ?? site.latitude,
        longitude: siteMeta?.longitude ?? site.longitude,
        isActive: siteMeta?.isActive ?? site.isActive,
      }
      const savedModelUrl = await loadOwnerModelUrl(site.id).catch(() => null)
      return savedModelUrl ? { ...merged, modelUrl: savedModelUrl } : merged
    }))
  }

  const assignments = await operatorsApi.assignments()
  if (!Array.isArray(assignments)) {
    throw new Error("The assignment service returned an invalid site list. Please try again.")
  }
  const projections = await Promise.allSettled(
    assignments.map(readAssignedOperatorSite),
  )
  const available = projections.flatMap((result) =>
    result.status === "fulfilled" ? [result.value] : [],
  )
  if (assignments.length > 0 && available.length === 0) {
    const firstFailure = projections.find(result => result.status === "rejected")
    throw firstFailure?.status === "rejected" ? firstFailure.reason : new Error("Assigned parking sites are unavailable.")
  }
  return Promise.all(available.map(async (site) => {
    const savedModelUrl = await loadOwnerModelUrl(site.id).catch(() => null)
    return savedModelUrl ? { ...site, modelUrl: savedModelUrl } : site
  }))
}

export async function refreshOperatorSite(site: OperatorSite): Promise<OperatorSite> {
  const updated = await readAssignedOperatorSite({
    siteId: site.id, tenantId: site.tenantId,
  })
  return { ...updated, modelUrl: site.modelUrl ?? updated.modelUrl }
}

export async function readAssignedOperatorSite(assignment: { siteId: string; tenantId: string }): Promise<OperatorSite> {
      const projection = await readOperatorLayout(() => parkingApi.operationalLayout(assignment.siteId))
      if (projection?.siteId && projection.siteId !== assignment.siteId) {
        throw new Error("The parking service returned a layout for a different site.")
      }
      if (projection && projection.siteId === assignment.siteId &&
          typeof projection.siteCode === "string" && typeof projection.siteName === "string" &&
          Array.isArray(projection.floors) && Array.isArray(projection.slots)) {
        return { ...siteFromOperationalLayout(projection, assignment.tenantId) }
      }

      // shortcut: older Facility deployments can return an incomplete projection; use their scoped Operator layout until upgraded.
      const legacy = await readOperatorLayout(() => parkingApi.operatorLayout(assignment.siteId))
      if (legacy?.site?.id !== assignment.siteId ||
          !Array.isArray(legacy.units) || !Array.isArray(legacy.slots) || !Array.isArray(legacy.capacityViews)) {
        throw new Error("The parking service returned an incomplete layout for this assigned site.")
      }
      return { ...siteFromStructure(legacy) }
}

function toBooking(reservation: GateReservation): Booking {
  const paymentMethod = mapPaymentMethod(reservation.paymentMethod)
  return {
    id: reservation.id,
    driverId: reservation.accountId,
    lotId: reservation.siteId,
    lotName: reservation.siteName,
    slotId: reservation.slotId ?? "",
    slotNumber: reservation.slotNumber,
    licensePlate: reservation.licensePlate,
    startTime: reservation.startTime,
    endTime: reservation.endTime,
    status: reservation.status,
    paymentStatus: reservation.paymentStatus ?? undefined,
    completedAt: reservation.exitTime ?? undefined,
    entryTime: reservation.entryTime ?? undefined,
    entryImageUrl: reservation.entryImageUrl,
    exitImageUrl: reservation.exitImageUrl,
    paymentMethod,
    amount: reservation.amount ?? 0,
    createdAt: reservation.createdAt,
  }
}

const PAYMENT_METHOD_MAP: Record<string, PaymentMethod> = {
  VNPAY: "vnpay",
  MOMO: "momo",
  ZALOPAY: "zalopay",
  VISA: "visa",
  CREDIT_CARD: "visa",
  APPLEPAY: "applepay",
  APPLE_PAY: "applepay",
  QR: "qr",
}

function mapPaymentMethod(method: string | null): PaymentMethod | undefined {
  if (!method) return undefined
  return PAYMENT_METHOD_MAP[method.toUpperCase()]
}

async function reservationRequest<T>(
  path: string,
  method = "GET",
  body?: unknown,
): Promise<T> {
  const result = await request<Response<T>>(
    path,
    method,
    body,
    "/api/reservations",
    reservationServer,
  )
  if (!result.success) throw new Error("Reservation request failed.")
  return result.data
}

async function parkingSessionRequest<T>(
  path: string,
  method = "GET",
  body?: unknown,
): Promise<T> {
  const result = await request<Response<T>>(
    path,
    method,
    body,
    "/api/parking-sessions",
    reservationServer,
  )
  if (!result.success) throw new Error("Parking session request failed.")
  return result.data
}

async function operationsRequest<T>(
  siteId: string,
  path: string,
  method = "GET",
  body?: unknown,
): Promise<T> {
  const result = await request<Response<T>>(
    path,
    method,
    body,
    `/api/operator/sites/${siteId}`,
    parkingServer,
  )
  if (!result.success) throw new Error("Operator request failed.")
  return result.data
}

async function paymentRequest<T>(
  path: string,
  method = "GET",
  body?: unknown,
  prefix = "/api/v1/payments",
  headers?: Record<string, string>,
): Promise<T> {
  const result = await request<Response<T>>(
    path,
    method,
    body,
    prefix,
    paymentServer,
    headers,
  )
  if (!result.success) throw new Error("Payment request failed.")
  return result.data
}

async function checkoutRequest<T>(
  path: string,
  method = "GET",
  body?: unknown,
): Promise<T> {
  const result = await request<Response<T>>(
    path,
    method,
    body,
    "/api/checkout",
    reservationServer,
  )
  if (!result.success) throw new Error("Checkout request failed.")
  return result.data
}

export interface PricingResult {
  finalAmountVnd: number
  currency: string
  totalParkedMinutes: number
  isFreeStay: boolean
}

export interface PaymentOrder {
  orderId: string
  orderCode: string
  amount: number
  status: string
  expiresAt: string
}

export interface PaymentCheckout {
  paymentTransactionId: string
  orderCode: number
  amount: number
  checkoutUrl: string
  status: string
  expiresAt: string
}

export interface PaymentTransactionStatus {
  transactionId: string
  orderId: string
  amount: number
  status: string
  paidAt: string | null
  isAuthoritative: boolean
}

export const paymentApi = {
  monthlyCoverage: (siteId: string, plateNumber: string) =>
    checkoutRequest<{ isCovered: boolean; amountDueVnd: number | null }>(
      `/monthly-coverage?siteId=${encodeURIComponent(siteId)}&plateNumber=${encodeURIComponent(plateNumber)}`,
    ),
  prepare: (body: {
    siteId: string
    referenceId: string
    vehicleType: string
    entryTime: string
    sessionId?: string
    reservationId?: string
    plateNumber?: string
    imageData?: string
    developmentTestPayOs?: boolean
  }) => {
    const referenceId = body.reservationId ?? body.sessionId
    if (!referenceId) throw new Error("A reservation or session is required.")
    const path = body.reservationId
      ? `/reservations/${encodeURIComponent(referenceId)}/prepare?siteId=${encodeURIComponent(body.siteId)}`
      : `/sessions/${encodeURIComponent(referenceId)}${body.developmentTestPayOs ? "/prepare-test-payos" : "/prepare"}?siteId=${encodeURIComponent(body.siteId)}`
    return checkoutRequest<{ pricing: PricingResult; order: PaymentOrder | null; isMonthlyCovered: boolean }>(
      path,
      "POST",
      { plateNumber: body.plateNumber, imageData: body.imageData },
    )
  },
  calculate: (body: {
    tenantId: string
    siteId: string
    vehicleType: string
    entryTime: string
    exitTime: string
    sessionId?: string
    reservationId?: string
  }) => {
    const referenceId = body.reservationId ?? body.sessionId
    if (!referenceId) throw new Error("A reservation or session is required.")
    return checkoutRequest<PricingResult>("/pricing", "POST", {
      siteId: body.siteId,
      referenceId,
      referenceType: body.reservationId ? "RESERVATION" : "PARKING_SESSION",
      vehicleType: body.vehicleType,
      entryTime: body.entryTime,
      exitTime: body.exitTime,
    })
  },
  createOrder: (body: {
    tenantId: string
    siteId: string
    referenceId: string
    referenceType: "RESERVATION" | "PARKING_SESSION"
    amount: number
    accountId?: string
    idempotencyKey: string
  }) => {
    throw new Error("Payment orders must be prepared by OperationService.")
  },
  initiate: (orderId: string, idempotencyKey: string, siteId: string) =>
    checkoutRequest<PaymentCheckout>(
      `/orders/${encodeURIComponent(orderId)}/payos`,
      "POST",
      // Requires OperationService to accept and forward both URLs to PaymentService.
      { idempotencyKey, ...operatorCheckoutReturnUrls(siteId) },
    ),
  cash: (orderId: string, idempotencyKey: string) =>
    checkoutRequest<PaymentTransactionStatus>(
      `/orders/${encodeURIComponent(orderId)}/cash`,
      "POST",
      { idempotencyKey },
    ),
  demoPay: (orderId: string) =>
    checkoutRequest<PaymentTransactionStatus>(`/orders/${encodeURIComponent(orderId)}/demo-pay`, "POST"),
  status: (transactionId: string) =>
    checkoutRequest<PaymentTransactionStatus>(`/transactions/${encodeURIComponent(transactionId)}/status`),
}

export const reservationApi = {
  async list(siteId: string) {
    const items = await reservationRequest<GateReservation[]>(`?siteId=${encodeURIComponent(siteId)}`)
    return items.map(toBooking)
  },

  listParkingSessions(siteId: string) {
    return parkingSessionRequest<ParkingSessionHistoryEntry[]>(
      `?siteId=${encodeURIComponent(siteId)}`,
    )
  },

  findActiveParkingSessionByPlate(siteId: string, plate: string) {
    return parkingSessionRequest<{ sessionId: string }>(
      `/active/lookup?siteId=${encodeURIComponent(siteId)}&plate=${encodeURIComponent(plate)}`,
    )
  },

  scanParkingSession(siteId: string, referenceId: string, slotId: string) {
    return parkingSessionRequest<ParkingSessionHistoryEntry>(
      `/${encodeURIComponent(referenceId)}/scan?siteId=${encodeURIComponent(siteId)}`,
      "POST",
      { slotId },
    )
  },

  async lookup(siteId: string, query: string) {
    const item = await reservationRequest<GateReservation>(
      `/lookup?siteId=${encodeURIComponent(siteId)}&query=${encodeURIComponent(query)}`,
    )
    return toBooking(item)
  },

  async checkIn(siteId: string, reservationId: string, plateNumber?: string, imageData?: string) {
    const item = await reservationRequest<GateReservation>(
      `/${encodeURIComponent(reservationId)}/check-in?siteId=${encodeURIComponent(siteId)}`,
      "POST",
      { plateNumber, imageData },
    )
    return toBooking(item)
  },

  async checkOut(siteId: string, reservationId: string, plateNumber?: string, imageData?: string) {
    const item = await reservationRequest<GateReservation>(
      `/${encodeURIComponent(reservationId)}/check-out?siteId=${encodeURIComponent(siteId)}`,
      "POST",
      { plateNumber, imageData },
    )
    return toBooking(item)
  },

  walkInLookup(siteId: string, plate: string) {
    return parkingSessionRequest<WalkInParkingSession>(
      `/walk-in/lookup?siteId=${encodeURIComponent(siteId)}&plate=${encodeURIComponent(plate)}`,
    )
  },

  walkInCheckIn(siteId: string, plateNumber: string, imageData?: string, vehicleType?: string, slotId?: string) {
    return parkingSessionRequest<WalkInParkingSession>(
      `/walk-in/check-in?siteId=${encodeURIComponent(siteId)}`,
      "POST",
      { plateNumber, imageData, vehicleType, slotId },
    )
  },

  walkInCheckOut(siteId: string, sessionId: string, plateNumber: string, imageData?: string) {
    return parkingSessionRequest<WalkInParkingSession>(
      `/${encodeURIComponent(sessionId)}/walk-in/check-out?siteId=${encodeURIComponent(siteId)}`,
      "POST",
      { plateNumber, imageData },
    )
  },
}

export const operatorOperationsApi = {
  listTickets: (siteId: string) =>
    operationsRequest<SupportTicket[]>(siteId, "/tickets"),

  createTicket: (siteId: string, body: { subject: string; message: string; bookingId?: string }) =>
    operationsRequest<SupportTicket>(siteId, "/tickets", "POST", body),

  updateTicket: (
    siteId: string,
    ticketId: string,
    status: SupportTicket["status"],
    resolutionNote?: string,
  ) =>
    operationsRequest<SupportTicket>(
      siteId,
      `/tickets/${encodeURIComponent(ticketId)}`,
      "PATCH",
      { status, resolutionNote },
    ),

  listIncidents: (siteId: string) =>
    operationsRequest<OperatorIncident[]>(siteId, "/incidents"),

  createIncident: (siteId: string, body: { type: string; details: string }) =>
    operationsRequest<OperatorIncident>(siteId, "/incidents", "POST", body),

  resolveIncident: (siteId: string, incidentId: string) =>
    operationsRequest<OperatorIncident>(
      siteId,
      `/incidents/${encodeURIComponent(incidentId)}`,
      "PATCH",
    ),

  listAuditEvents: (siteId: string) =>
    operationsRequest<OperatorAuditEvent[]>(siteId, "/audit"),

  recordAuditEvent: (siteId: string, body: { action: string; details: string }) =>
    operationsRequest<void>(siteId, "/audit", "POST", body),

  async listNotifications(siteId: string) {
    const items = await operationsRequest<Array<{
      id: string
      recipientId: string
      type: AppNotification["type"]
      title: string
      message: string
      timestamp: string
      isRead: boolean
      relatedEntityId?: string | null
    }>>(siteId, "/notifications")
    return items.map((item): AppNotification => ({
      id: item.id,
      recipientId: item.recipientId,
      recipientRole: "operator",
      type: item.type,
      title: item.title,
      message: item.message,
      timestamp: item.timestamp,
      isRead: item.isRead,
      relatedEntityId: item.relatedEntityId ?? undefined,
    }))
  },

  markNotificationRead: (siteId: string, notificationId: string) =>
    operationsRequest<void>(
      siteId,
      `/notifications/${encodeURIComponent(notificationId)}/read`,
      "PATCH",
    ),

  listEmergencyRestrictions: (siteId: string) =>
    operationsRequest<EmergencyRestriction[]>(siteId, "/emergency-restrictions"),

  createEmergencyRestriction: (siteId: string, body: CreateEmergencyRestrictionInput) =>
    operationsRequest<EmergencyRestriction>(siteId, "/emergency-restrictions", "POST", body),

  releaseEmergencyRestriction: (siteId: string, restrictionId: string) =>
    operationsRequest<EmergencyRestriction>(
      siteId,
      `/emergency-restrictions/${encodeURIComponent(restrictionId)}`,
      "DELETE",
    ),
}
