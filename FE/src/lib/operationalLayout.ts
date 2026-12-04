// Two-axis operational layout contract — 3D Digital Twin API v1.2.0 (SPARK-228).
//
// The physical and reservation axes are deliberately kept separate. Never collapse
// them into a single `status` field: the contract makes that a HIGH risk (R2), because
// a bay can be OCCUPIED + PROTECTED and only AVAILABLE + UNRESERVED is bookable.

export type PhysicalState = 'AVAILABLE' | 'OCCUPIED' | 'UNKNOWN' | 'MAINTENANCE' | 'UNAVAILABLE'
export type ReservationState = 'UNRESERVED' | 'RESERVED' | 'PROTECTED' | 'BACKUP'
export type SessionType = 'STANDARD' | 'EV_CHARGING' | 'RESERVED' | 'VIP'
export type SupportedVehicleType = 'CAR' | 'MOTORCYCLE' | 'OVERSIZED'
export type SlotType = 'STANDARD' | 'EV' | 'DISABLED' | 'VIP'

/** Raw mesh name used for FR-MAP-03 binding, e.g. `CarParkingSpace_008 2`. */
export const SLOT_CODE_PATTERN = /^[A-Za-z0-9_-]+( [A-Za-z0-9_-]+)?$/

export interface SlotCoordinates3D {
  x: number
  y: number
  z: number
}

export interface SlotFeatures {
  covered?: boolean
  hasCharger?: boolean
  chargerPowerKw?: number | null
  [key: string]: unknown
}

export interface ApproachingReservation {
  reservationId?: string | null
  requestedSlotCode?: string | null
  allocatedSlotCode?: string | null
  isReallocated?: boolean | null
  reallocationReason?: string | null
  expectedArrivalTime?: string | null
  gracePeriodExpiresAt?: string | null
  [key: string]: unknown
}

export interface SlotOperatorContext {
  activeSessionId?: string | null
  maskedPlate?: string | null
  approachingReservation?: ApproachingReservation | null
  [key: string]: unknown
}

export type AvailabilityEvaluationMode = 'current' | 'futurePoint' | 'interval'

export interface AvailabilityEvaluation {
  mode: AvailabilityEvaluationMode | 'Current' | 'FuturePoint' | 'Interval' | string
  targetAt?: string | null
  startAt?: string | null
  endAt?: string | null
}

export interface AvailabilityBindingDto {
  tenantId: string
  siteId: string
  configurationVersion: string
  modelAssetRevision: string
  registeredMappingRevision: string
  category: string
  evaluation: AvailabilityEvaluation
}

export type AvailabilityMeasureQuality = 'exact' | 'lowerBound' | 'unknown' | 'inapplicable'

export interface AvailabilityMeasureDto {
  quality: AvailabilityMeasureQuality | string
  exact: number | null
  minimum: number | null
}

export type AvailabilityOverlay = 'BACKUP' | 'RESERVED' | 'PROTECTED' | 'UNRESERVED'

export interface ResourceAvailabilityCalculationDto {
  commercialCommitment: boolean | null
  unpaidCommitment: boolean | null
  advanceProtection: boolean | null
  effectiveAllocation: boolean | null
  fixedBackup: boolean | null
  eligibleAtPoint: boolean | null
  overlay: AvailabilityOverlay | null
  generallyAvailable: boolean | null
  intervalCompatible: boolean | null
}

export interface SlotPrivateAvailabilityDto {
  actuallyOccupied: boolean | null
  occupiedAtTarget: boolean | null
  calculation: ResourceAvailabilityCalculationDto | null
}

export type AvailabilityOutcome = 'evaluated' | 'degraded'

export type AvailabilityDegradedReason =
  | 'TARGET_ELAPSED'
  | 'CALCULATION_UNKNOWN'
  | 'REGISTERED_INCOMPLETE'
  | 'VISIBLE_INCOMPLETE'
  | 'PARTIAL_EVIDENCE'
  | 'IDENTITY_UNRESOLVED'
  | 'BINDING_DRIFT'
  | 'VIEW_GENERATION_DRIFT'
  | 'DUPLICATE_SLOT_RESULT'
  | 'DEPENDENCY_UNAVAILABLE'
  | 'DEPENDENCY_TIMEOUT'
  | 'RATE_LIMITED'
  | 'UNAUTHENTICATED'
  | 'FORBIDDEN'
  | 'VALIDATION_FAILED'
  | 'REQUEST_TOO_LARGE'

export interface OperationalLayoutPrivateAvailabilityDto {
  binding: AvailabilityBindingDto
  pointComplete: boolean
  stayComplete: boolean
  visibleComplete: boolean
  g: AvailabilityMeasureDto
  w: AvailabilityMeasureDto
  b: AvailabilityMeasureDto
  outcome: AvailabilityOutcome | string
  reason: AvailabilityDegradedReason | string | null
  viewGeneration?: string | null
}

export interface SlotVisualStateDto {
  slotId: string
  slotCode: string
  floorId: string
  floorCode: string
  zoneCode?: string | null
  rowCode?: string | null
  supportedVehicleType: SupportedVehicleType
  slotType: SlotType
  physicalState: PhysicalState
  reservationState: ReservationState
  sessionType?: SessionType | null
  isEvCharging: boolean
  isBookable?: boolean | null
  coordinates3d?: SlotCoordinates3D | null
  features?: SlotFeatures | null
  operatorContext?: SlotOperatorContext | null
  updatedAt: string
  availability?: SlotPrivateAvailabilityDto | null
}

export interface MotorcycleCapacity {
  maxCapacity: number
  occupiedCount: number
  availableCount: number
}

export interface ZoneCapacity {
  zoneId: string
  zoneCode: string
  floorCode: string
  name?: string | null
  maxCapacity: number
  occupiedCount: number
  allocatedSlotCount?: number
  zoneOnlyReservedCount: number
}

export interface LayoutMetrics {
  totalPhysicalCapacity: number
  occupiedCount: number
  reservedCount: number
  availableCarSlots?: number | null
  motorcycleCapacity: MotorcycleCapacity
  zoneCapacities?: ZoneCapacity[]
}

export interface FloorProjection {
  floorId: string
  floorCode: string
  name: string
  level: number
  maxCapacity: number
}

/**
 * Owner-planned maintenance window carried on the operational projection.
 * `enforcementState` is `pending` until Operations acknowledges the closure;
 * only `acknowledged` windows override slot visuals to `MAINTENANCE`.
 */
export interface OperationalMaintenanceWindow {
  id: string
  scope?: 'SITE' | 'UNIT' | 'SLOT' | string | null
  unitId?: string | null
  slotId?: string | null
  start: string
  end: string
  reason: string
  enforcementState: string
}

export interface OperationalServiceAvailability {
  state: string
  closedUntil?: string | null
  reason?: string | null
  activeWindows: OperationalMaintenanceWindow[]
}

export interface OperationalLayoutProjection {
  siteId: string
  siteCode: string
  siteName: string
  contractVersion: string
  generatedAt: string
  isFresh: boolean
  stalenessThresholdSeconds: number
  metrics?: LayoutMetrics | null
  floors: FloorProjection[]
  slots: SlotVisualStateDto[]
  /** Absent on v1.2.0 responses from a site without any maintenance windows. */
  serviceAvailability?: OperationalServiceAvailability | null
  /** Authoritative private .3b site availability (SPARK-407-B/C). */
  privateAvailability?: OperationalLayoutPrivateAvailabilityDto | null
}

export interface OperationalLayoutEnvelope {
  success: boolean
  data: OperationalLayoutProjection
}

/**
 * Presentation state derived from the two contract axes.
 *
 * `unknown` is the fail-closed value: it must never be rendered as an empty or
 * available bay (acceptance A4).
 */
export type SlotVisualState =
  | 'available'
  | 'occupied'
  | 'reserved'
  | 'backup'
  | 'maintenance'
  | 'unavailable'
  | 'unknown'

/** Base colour class, driven by the physical axis only. */
export const PHYSICAL_STATE_VISUAL: Record<PhysicalState, SlotVisualState> = {
  AVAILABLE: 'available',
  OCCUPIED: 'occupied',
  UNKNOWN: 'unknown',
  MAINTENANCE: 'maintenance',
  UNAVAILABLE: 'unavailable',
}

/**
 * Reservation overlay. Only applied when the physical axis is AVAILABLE: the
 * contract keeps an occupied bay OCCUPIED even when it is PROTECTED or BACKUP.
 *
 * BACKUP is a distinct visual state, not a synonym for RESERVED: an operator
 * who designates a bay as an operational buffer must be able to tell it apart
 * from a normal reservation (SPARK-228 follow-up).
 */
export const RESERVATION_STATE_VISUAL: Record<ReservationState, SlotVisualState> = {
  UNRESERVED: 'available',
  RESERVED: 'reserved',
  PROTECTED: 'reserved',
  BACKUP: 'backup',
}

/** Records are read with an explicit miss branch so a drifted value fails closed. */
export function mapSlotVisualState(
  slot: Pick<SlotVisualStateDto, 'physicalState' | 'reservationState'> | null | undefined,
): SlotVisualState {
  if (!slot) return 'unknown'

  const physical = PHYSICAL_STATE_VISUAL[slot.physicalState]
  if (!physical) return 'unknown'
  if (physical !== 'available') return physical

  return RESERVATION_STATE_VISUAL[slot.reservationState] ?? 'unknown'
}

/**
 * Booking eligibility. The server value wins when present; otherwise it is
 * derived from the two axes so a missing field can never read as bookable.
 */
export function isSlotBookable(
  slot:
    | (Pick<SlotVisualStateDto, 'physicalState' | 'reservationState'> & {
        isBookable?: boolean | null
      })
    | null
    | undefined,
): boolean {
  if (!slot) return false
  if (typeof slot.isBookable === 'boolean') return slot.isBookable
  return slot.physicalState === 'AVAILABLE' && slot.reservationState === 'UNRESERVED'
}

/**
 * Staleness is decided by the server: the threshold always comes from the
 * response, never from a hard-coded value. A missing or nonsensical threshold,
 * an explicit `isFresh: false`, or an unparsable timestamp all fail closed.
 */
export function isLayoutStale(
  layout: Pick<OperationalLayoutProjection, 'generatedAt' | 'isFresh' | 'stalenessThresholdSeconds'> | null | undefined,
  now: number = Date.now(),
): boolean {
  if (!layout) return true
  if (layout.isFresh !== true) return true

  const threshold = layout.stalenessThresholdSeconds
  if (typeof threshold !== 'number' || !Number.isFinite(threshold) || threshold <= 0) return true

  const generatedAt = Date.parse(layout.generatedAt)
  if (Number.isNaN(generatedAt)) return true

  return now - generatedAt > threshold * 1000
}

/** Age of the snapshot in seconds, or `null` when the timestamp is unusable. */
export function layoutAgeSeconds(
  layout: Pick<OperationalLayoutProjection, 'generatedAt'> | null | undefined,
  now: number = Date.now(),
): number | null {
  if (!layout) return null
  const generatedAt = Date.parse(layout.generatedAt)
  if (Number.isNaN(generatedAt)) return null
  return Math.max(0, Math.round((now - generatedAt) / 1000))
}

export type SlotCodeMatch = 'exact' | 'none'

/**
 * FR-MAP-03 binding: the contract `slotCode` is the raw GLB mesh name, so the
 * comparison is exact and case-sensitive. No prefix stripping, no index fallback.
 */
export function matchSlotCode(meshNames: readonly string[], slotCode: string): SlotCodeMatch {
  if (!slotCode) return 'none'
  return meshNames.includes(slotCode) ? 'exact' : 'none'
}

export interface SlotCodeMatchReport {
  matched: Map<string, string>
  unmatchedSlotCodes: string[]
  unmatchedMeshNames: string[]
}

/**
 * Dev-only fixture accessor for `parkingApi.operationalLayout`.
 *
 * Returns `null` unless `VITE_OPERATIONAL_LAYOUT_FIXTURE === 'true'` and Vite's
 * DEV flag are both set, so production always hits the parking API. The accessor
 * lives here rather than in `parkingApi.ts` only because the existing CommonJS
 * test harnesses transpile `parkingApi.ts` and cannot parse a second
 * `import.meta.env` reference there.
 */
export function operationalFixtureMode(): boolean {
  return import.meta.env.VITE_OPERATIONAL_LAYOUT_FIXTURE === 'true' && import.meta.env.DEV
}

export async function readOperationalLayoutFixture(): Promise<OperationalLayoutProjection | null> {
  if (!operationalFixtureMode()) {
    return null
  }

  const module = await import('../fixtures/slots-operational-fixture.json')
  const envelope = (module.default ?? module) as OperationalLayoutEnvelope
  if (envelope.success === false) throw new Error('Parking request failed.')

  // JSON fixtures keep deterministic identities and a fixed captured timestamp.
  // Only the dev-only loaded snapshot gets a current observation time.
  return { ...envelope.data, generatedAt: new Date().toISOString() }
}

/**
 * Display-only label for a bay.
 *
 * The raw `slotCode` is the FR-MAP-03 binding key (it must equal the GLB mesh
 * name exactly), so it is never rewritten for the data layer. This function
 * exists purely for what a human reads on screen: the asset names
 * `CarParkingSpace_008` and `CarParkingSpace_008 2` (Blender duplicate suffix)
 * become `CAR-008` and `CAR-008-2`, and `PARKING_EV_CAR_001` becomes `EV-001`.
 * Codes that already look human (`CAR-01`, `MOTO-02`) pass through untouched.
 */
export function formatSlotLabel(slotCode: string | null | undefined): string {
  const raw = (slotCode ?? '').trim()
  if (!raw) return ''

  const car = /^CarParkingSpace_(\d+)(?:\s+(\d+))?$/i.exec(raw)
  if (car) return car[2] ? `CAR-${car[1]}-${car[2]}` : `CAR-${car[1]}`

  const ev = /^PARKING_EV_CAR_(\d+)$/i.exec(raw)
  if (ev) return `EV-${ev[1]}`

  return raw.replace(/_/g, " ")
}

/** Same rule as {@link matchSlotCode}, for a whole site; used for diagnostics. */
export function matchSlotCodes(
  meshNames: readonly string[],
  slotCodes: readonly string[],
): SlotCodeMatchReport {
  const meshSet = new Set(meshNames)
  const matched = new Map<string, string>()
  const unmatchedSlotCodes: string[] = []

  for (const slotCode of slotCodes) {
    if (slotCode && meshSet.has(slotCode)) matched.set(slotCode, slotCode)
    else unmatchedSlotCodes.push(slotCode)
  }

  const matchedMeshes = new Set(matched.values())
  const unmatchedMeshNames = meshNames.filter((name) => !matchedMeshes.has(name))

  return { matched, unmatchedSlotCodes, unmatchedMeshNames }
}

export const UNKNOWN_AVAILABILITY_MEASURE: AvailabilityMeasureDto = {
  quality: 'unknown',
  exact: null,
  minimum: null,
}

export const INAPPLICABLE_AVAILABILITY_MEASURE: AvailabilityMeasureDto = {
  quality: 'inapplicable',
  exact: null,
  minimum: null,
}

const NEUTRAL_AVAILABILITY_REASONS = new Set<string>([
  'IDENTITY_UNRESOLVED',
  'BINDING_DRIFT',
  'VIEW_GENERATION_DRIFT',
  'DUPLICATE_SLOT_RESULT',
  'DEPENDENCY_UNAVAILABLE',
  'DEPENDENCY_TIMEOUT',
  'RATE_LIMITED',
  'UNAUTHENTICATED',
  'FORBIDDEN',
  'VALIDATION_FAILED',
  'REQUEST_TOO_LARGE',
  'TARGET_ELAPSED',
  'CALCULATION_UNKNOWN',
  'MODEL_ASSET_REVISION_DRIFT',
  'REGISTERED_MAPPING_REVISION_DRIFT',
  'CONFIGURATION_VERSION_DRIFT',
])

const VALID_AVAILABILITY_OVERLAYS: ReadonlySet<AvailabilityOverlay> = new Set([
  'BACKUP',
  'RESERVED',
  'PROTECTED',
  'UNRESERVED',
])

/**
 * Normalizes the .3b evaluation mode string (`current | futurePoint | interval`).
 * Operations `.3b` already supports `futurePoint` (returning `g` applicable and
 * `w = unknown` until AV-E2d, never `0`); FE defers `futurePoint` UI selection
 * controls to SPARK-407-D.
 */
export function normalizeEvaluationMode(
  raw: string | null | undefined,
): AvailabilityEvaluationMode | null {
  switch (raw) {
    case 'current':
    case 'Current':
      return 'current'
    case 'futurePoint':
    case 'FuturePoint':
      return 'futurePoint'
    case 'interval':
    case 'Interval':
      return 'interval'
    default:
      return null
  }
}

export function availabilityQualityLabel(
  quality: AvailabilityMeasureQuality | string | null | undefined,
): string {
  switch (quality) {
    case 'exact':
      return 'Exact'
    case 'lowerBound':
      return 'Lower bound'
    case 'inapplicable':
      return 'Not applicable'
    default:
      return 'Unknown'
  }
}

/**
 * Formats a `.3b` availability measure in English without collapsing `lowerBound`
 * with `minimum = 0` to "No availability" or substituting `unknown` with `0`.
 * Supports signed integer values on private `w`.
 */
export function formatAvailabilityMeasure(
  measure: AvailabilityMeasureDto | null | undefined,
): string {
  if (!measure) return 'Availability unknown'
  if (
    measure.quality === 'exact' &&
    typeof measure.exact === 'number' &&
    Number.isInteger(measure.exact)
  ) {
    return String(measure.exact)
  }
  if (
    measure.quality === 'lowerBound' &&
    typeof measure.minimum === 'number' &&
    Number.isInteger(measure.minimum)
  ) {
    return `At least ${measure.minimum}; exact availability unknown`
  }
  if (measure.quality === 'inapplicable') {
    return 'Not applicable'
  }
  return 'Availability unknown'
}

export interface PrivateSlotAxesResult {
  physicalState: PhysicalState
  reservationState: ReservationState | null
  visualState: SlotVisualState
}

/**
 * Maps a single `.3b` slot availability item (joined strictly by registered `SlotId`)
 * into two-axis visual states. Visible-only or unresolved items (`calculation: null`
 * when not occupied) fail closed to `unknown`, never `available`.
 */
export function mapPrivateResourceToSlotAxes(
  resource: SlotPrivateAvailabilityDto | null | undefined,
  structuralPhysicalState?: PhysicalState | null,
): PrivateSlotAxesResult {
  if (!resource) {
    return { physicalState: 'UNKNOWN', reservationState: null, visualState: 'unknown' }
  }

  const rawOverlay = resource.calculation?.overlay
  const overlay: ReservationState | null =
    rawOverlay && VALID_AVAILABILITY_OVERLAYS.has(rawOverlay) ? rawOverlay : null

  if (resource.actuallyOccupied === true) {
    return {
      physicalState: 'OCCUPIED',
      reservationState: overlay,
      visualState: 'occupied',
    }
  }

  if (structuralPhysicalState === 'MAINTENANCE') {
    return {
      physicalState: 'MAINTENANCE',
      reservationState: overlay,
      visualState: 'maintenance',
    }
  }

  if (structuralPhysicalState === 'UNAVAILABLE') {
    return {
      physicalState: 'UNAVAILABLE',
      reservationState: overlay,
      visualState: 'unavailable',
    }
  }

  const calc = resource.calculation
  if (!calc || resource.actuallyOccupied === null || calc.eligibleAtPoint == null) {
    return { physicalState: 'UNKNOWN', reservationState: null, visualState: 'unknown' }
  }

  if (calc.eligibleAtPoint === false) {
    return {
      physicalState: 'UNAVAILABLE',
      reservationState: overlay,
      visualState: 'unavailable',
    }
  }

  if (overlay === 'BACKUP' || overlay === 'RESERVED' || overlay === 'PROTECTED') {
    return {
      physicalState: 'AVAILABLE',
      reservationState: overlay,
      visualState: mapSlotVisualState({ physicalState: 'AVAILABLE', reservationState: overlay }),
    }
  }

  if (overlay === 'UNRESERVED' && calc.generallyAvailable === true) {
    return {
      physicalState: 'AVAILABLE',
      reservationState: 'UNRESERVED',
      visualState: 'available',
    }
  }

  return { physicalState: 'UNKNOWN', reservationState: null, visualState: 'unknown' }
}

export interface ResolveLayoutAvailabilityOptions {
  expectedModelAssetRevision?: string | null
  expectedRegisteredMappingRevision?: string | null
  expectedConfigurationVersion?: string | null
}

export interface ResolvedLayoutAvailability {
  status: 'evaluated' | 'degraded' | 'unavailable' | 'drift'
  isNeutral: boolean
  outcome: 'evaluated' | 'degraded'
  reason: string | null
  mode: AvailabilityEvaluationMode
  binding: AvailabilityBindingDto | null
  g: AvailabilityMeasureDto
  w: AvailabilityMeasureDto
  b: AvailabilityMeasureDto
  pointComplete: boolean
  stayComplete: boolean
  visibleComplete: boolean
  viewGeneration: string | null
  resourcesBySlotId: Map<string, SlotPrivateAvailabilityDto>
  notice: string | null
}

function isNonBlankRevision(value: unknown): value is string {
  return typeof value === 'string' && value.trim().length > 0 && value.trim().toLowerCase() !== 'unknown'
}

function buildNeutralAvailability(
  status: 'unavailable' | 'drift',
  reason: string,
  mode: AvailabilityEvaluationMode,
  binding: AvailabilityBindingDto | null,
  viewGeneration: string | null,
  notice: string,
): ResolvedLayoutAvailability {
  return {
    status,
    isNeutral: true,
    outcome: 'degraded',
    reason,
    mode,
    binding,
    g: UNKNOWN_AVAILABILITY_MEASURE,
    w: mode === 'interval' ? INAPPLICABLE_AVAILABILITY_MEASURE : UNKNOWN_AVAILABILITY_MEASURE,
    b: mode === 'interval' ? UNKNOWN_AVAILABILITY_MEASURE : INAPPLICABLE_AVAILABILITY_MEASURE,
    pointComplete: false,
    stayComplete: false,
    visibleComplete: false,
    viewGeneration,
    resourcesBySlotId: new Map(),
    notice,
  }
}

/**
 * Validates and resolves TL-2's `privateAvailability` projection.
 *
 * Returns `null` for legacy v1.2.0 or sanitized projections without
 * `privateAvailability`. When `privateAvailability` is present, validates
 * binding identity and asset/mapping revisions, failing closed to `isNeutral: true`
 * on dependency errors or drift (never falling back to `availableCarSlots` or
 * `isBookable`).
 */
export function resolveLayoutAvailability(
  layout: OperationalLayoutProjection | null | undefined,
  options: ResolveLayoutAvailabilityOptions = {},
): ResolvedLayoutAvailability | null {
  const raw = layout?.privateAvailability
  if (!layout || raw == null) return null

  const binding = raw.binding ?? null
  const mode = normalizeEvaluationMode(binding?.evaluation?.mode) ?? 'current'
  const viewGeneration = raw.viewGeneration ?? null
  const rawReason = typeof raw.reason === 'string' && raw.reason.trim() ? raw.reason.trim() : null

  if (rawReason && NEUTRAL_AVAILABILITY_REASONS.has(rawReason)) {
    const isDrift = rawReason.includes('DRIFT')
    return buildNeutralAvailability(
      isDrift ? 'drift' : 'unavailable',
      rawReason,
      mode,
      binding,
      viewGeneration,
      isDrift
        ? '3D model or slot mapping revision changed. Displaying neutral 3D geometry until refreshed.'
        : 'Live availability is temporarily unavailable. Displaying neutral 3D geometry.',
    )
  }

  const validBinding =
    Boolean(binding) &&
    binding.siteId === layout.siteId &&
    isNonBlankRevision(binding.configurationVersion) &&
    isNonBlankRevision(binding.modelAssetRevision) &&
    isNonBlankRevision(binding.registeredMappingRevision) &&
    normalizeEvaluationMode(binding.evaluation?.mode) !== null

  if (!validBinding || !raw.g || !raw.w || !raw.b) {
    return buildNeutralAvailability(
      'unavailable',
      rawReason ?? 'INVALID_AVAILABILITY_BINDING',
      mode,
      binding,
      viewGeneration,
      'Live availability binding could not be verified. Displaying neutral 3D geometry.',
    )
  }

  if (
    isNonBlankRevision(options.expectedModelAssetRevision) &&
    binding.modelAssetRevision !== options.expectedModelAssetRevision
  ) {
    return buildNeutralAvailability(
      'drift',
      'MODEL_ASSET_REVISION_DRIFT',
      mode,
      binding,
      viewGeneration,
      '3D model asset revision differs from the backend availability binding. Displaying neutral 3D geometry.',
    )
  }

  if (
    isNonBlankRevision(options.expectedRegisteredMappingRevision) &&
    binding.registeredMappingRevision !== options.expectedRegisteredMappingRevision
  ) {
    return buildNeutralAvailability(
      'drift',
      'REGISTERED_MAPPING_REVISION_DRIFT',
      mode,
      binding,
      viewGeneration,
      'Registered slot mapping revision changed. Displaying neutral 3D geometry.',
    )
  }

  if (
    isNonBlankRevision(options.expectedConfigurationVersion) &&
    binding.configurationVersion !== options.expectedConfigurationVersion
  ) {
    return buildNeutralAvailability(
      'drift',
      'CONFIGURATION_VERSION_DRIFT',
      mode,
      binding,
      viewGeneration,
      'Site configuration version changed. Displaying neutral 3D geometry.',
    )
  }

  const resourcesBySlotId = new Map<string, SlotPrivateAvailabilityDto>()
  for (const slot of layout.slots ?? []) {
    if (!slot?.slotId || slot.availability == null) continue
    if (resourcesBySlotId.has(slot.slotId)) {
      return buildNeutralAvailability(
        'unavailable',
        'DUPLICATE_SLOT_RESULT',
        mode,
        binding,
        viewGeneration,
        'Duplicate slot availability entry detected. Displaying neutral 3D geometry.',
      )
    }
    resourcesBySlotId.set(slot.slotId, slot.availability)
  }

  const outcome: AvailabilityOutcome = raw.outcome === 'evaluated' ? 'evaluated' : 'degraded'
  return {
    status: outcome === 'degraded' ? 'degraded' : 'evaluated',
    isNeutral: false,
    outcome,
    reason: rawReason,
    mode,
    binding,
    g: raw.g,
    w: raw.w,
    b: raw.b,
    pointComplete: raw.pointComplete === true,
    stayComplete: raw.stayComplete === true,
    visibleComplete: raw.visibleComplete === true,
    viewGeneration,
    resourcesBySlotId,
    notice: outcome === 'degraded'
      ? `Degraded availability evidence${rawReason ? ` (${rawReason})` : ''}.`
      : null,
  }
}
