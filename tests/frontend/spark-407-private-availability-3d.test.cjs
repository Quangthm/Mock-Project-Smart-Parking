'use strict';

// SPARK-407-B/C FE tests:
// - Exact .3b measure formatting (exact / lowerBound / unknown / inapplicable, signed W, minimum=0 != "No availability")
// - Strict registered SlotId join (never label, array index, or GLB filename)
// - Visible-only rows (calculation: null) fail closed to unknown unless occupied
// - Dependency errors & modelAssetRevision / registeredMappingRevision drift -> neutral 3D geometry, no fallback to availableCarSlots/isBookable
// - Whole-site totals stay independent of floor/zone filter selection
// - No futurePoint UI controls in 407-B and no false claim that Operations .3b lacks futurePoint

const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const ts = require('../../FE/node_modules/typescript');

function loadModule(relativePath, imports = {}, globals = {}) {
  const fullPath = path.join(__dirname, '../../FE/src', relativePath);
  const source = fs
    .readFileSync(fullPath, 'utf8')
    .replace(/import\.meta\.env\.\w+/g, 'undefined');
  const js = ts.transpileModule(source, {
    compilerOptions: {
      module: ts.ModuleKind.CommonJS,
      target: ts.ScriptTarget.ES2022,
      jsx: ts.JsxEmit.React,
    },
  }).outputText;
  const context = {
    exports: {},
    console,
    Error,
    Map,
    Set,
    Promise,
    JSON,
    Date,
    URL: { createObjectURL: () => 'blob:test' },
    ...globals,
    require(name) {
      if (name in imports) return imports[name];
      throw new Error(`Unexpected import '${name}' in ${relativePath}`);
    },
  };
  vm.runInNewContext(js, context);
  return context.exports;
}

function createReactHarness() {
  const state = [];
  const refs = [];
  let cursor = 0;
  let currentEffects = null;

  const react = {
    useState(initial) {
      const index = cursor++;
      if (!(index in state)) {
        state[index] = typeof initial === 'function' ? initial() : initial;
      }
      return [
        state[index],
        value => {
          state[index] = typeof value === 'function' ? value(state[index]) : value;
        },
      ];
    },
    useMemo(compute) {
      return compute();
    },
    useCallback(fn) {
      return fn;
    },
    useRef(initial) {
      const index = cursor++;
      if (!(index in refs)) refs[index] = { current: initial };
      return refs[index];
    },
    useEffect(fn) {
      currentEffects.push(fn);
    },
  };

  return {
    react,
    render(run) {
      cursor = 0;
      currentEffects = [];
      const result = run();
      return { result, effects: currentEffects };
    },
  };
}

const windowStub = {
  setInterval: () => 1,
  clearInterval: () => {},
  setTimeout: () => 1,
  clearTimeout: () => {},
  addEventListener: () => {},
  removeEventListener: () => {},
  localStorage: {
    getItem: () => null,
    setItem: () => {},
    removeItem: () => {},
  },
  dispatchEvent: () => {},
};

const documentStub = {
  addEventListener: () => {},
  removeEventListener: () => {},
  visibilityState: 'visible',
};

const operationalLayout = loadModule('lib/operationalLayout.ts');
const parking3DConfig = loadModule('lib/3d/parking3DConfig.ts');

function loadOperatorApi() {
  return loadModule(
    'lib/operatorApi.ts',
    {
      './authApi': { request: async () => { throw new Error('unused request'); } },
      './operatorCheckoutReturn': { operatorCheckoutReturnUrls: () => ({}) },
      './store': { store: { getLots: () => [] } },
      './3d/ownerModelStorage': { loadOwnerModelUrl: async () => null },
      './parkingApi': { operatorsApi: {}, parkingApi: {} },
      './operationalLayout': operationalLayout,
      './3d/parking3DConfig': parking3DConfig,
      './types': {},
    },
    { window: windowStub, document: documentStub },
  );
}

function loadUseLotStatus(harness) {
  return loadModule(
    'roles/operator/parking-lot/useLotStatus.ts',
    {
      react: harness.react,
      '../../../lib/operationalLayout': operationalLayout,
      '../../../lib/operatorApi': {
        reservationApi: {
          listParkingSessions: async () => [],
          scanParkingSession: async () => ({}),
        },
      },
      '../../../lib/authApi': { AuthApiError: class AuthApiError extends Error {} },
      '../../../lib/operatorRealtimeResources': {
        invalidateOperatorGateResources() {},
        invalidateOperatorParkingSessions() {},
        reconcileOperatorLayout() {},
        subscribeOperatorLayout() {
          return () => {};
        },
        subscribeOperatorParkingSessions() {
          return () => {};
        },
      },
      '../../../lib/operatorLayoutLive': {},
      '../../../lib/types': {},
    },
    { window: windowStub, document: documentStub },
  );
}

const OUTDOOR_REV = parking3DConfig.PARKING_MODEL_ASSET_REVISIONS['outdoor_parking_lot.glb'];
const MAP_REV = 'map:sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef';

test('neutral Operator slots, views and KPI retain maintenance/unavailable while other physical states become unknown', () => {
  for (const useProjection of [true, false]) {
    const physicalStates = ['AVAILABLE', 'OCCUPIED', 'UNKNOWN', 'MAINTENANCE', 'UNAVAILABLE'];
    const projection = makePrivateProjection();
    projection.privateAvailability.reason = 'DEPENDENCY_UNAVAILABLE';
    projection.slots = physicalStates.map((physicalState, index) => ({
      ...projection.slots[0], slotId: `neutral-${index}`, physicalState, reservationState: 'RESERVED',
    }));
    const site = loadOperatorApi().siteFromOperationalLayout(projection, 'tenant-1');
    site.slots = site.slots.map((slot, index) => ({
      ...slot, physicalState: useProjection ? 'AVAILABLE' : physicalStates[index],
      reservationState: 'RESERVED', isBookable: true,
    }));
    if (!useProjection) projection.slots = [];
    const harness = createReactHarness();
    const hook = loadUseLotStatus(harness);
    const render = () => harness.render(() => hook.useLotStatus(site, '', 'all', { layout: projection })).result;
    let result = render();
    assert.equal(result.availabilitySummary.isNeutral, true);
    for (const [index, slot] of result.allSlots.entries()) {
      const physicalState = physicalStates[index];
      const preserved = physicalState === 'MAINTENANCE' || physicalState === 'UNAVAILABLE';
      assert.equal(slot.physicalState, preserved ? physicalState : 'UNKNOWN');
      assert.equal(slot.status, physicalState === 'MAINTENANCE' ? 'maintenance' : 'disabled');
      assert.equal(slot.reservationState, 'UNRESERVED');
      assert.equal(slot.isPhysicallyOccupied, false);
      assert.equal(slot.isBookable, false);
      const view = result.slotView(slot);
      assert.equal(view.physicalState, preserved ? physicalState : 'UNKNOWN');
      assert.equal(view.visualState, preserved ? physicalState.toLowerCase() : 'unknown');
      assert.equal(view.reservationState, null);
    }
    assert.equal(result.counts.maintenance, 1);
    assert.equal(result.counts.unavailable, 1);
    assert.equal(result.counts.unknown, 3);
    for (const filter of ['maintenance', 'unavailable']) {
      result.setStatusFilter(filter);
      result = render();
      assert.equal(result.filteredSlots.length, 1);
      assert.equal(result.slotView(result.filteredSlots[0]).visualState, filter);
    }
  }
});

function makePrivateProjection(overrides = {}) {
  return {
    siteId: 'site-1',
    siteCode: 'DEMO-HQ',
    siteName: 'DEMO-HQ',
    contractVersion: '1.2.0',
    generatedAt: '2026-12-01T09:00:00Z',
    isFresh: true,
    stalenessThresholdSeconds: 30,
    metrics: {
      totalPhysicalCapacity: 4,
      occupiedCount: 1,
      reservedCount: 0,
      availableCarSlots: 99, // Deliberate poisoned legacy value — must NEVER be used when 407-B/C is active
      motorcycleCapacity: { maxCapacity: 0, occupiedCount: 0, availableCount: 0 },
    },
    floors: [
      { floorId: 'floor-1', floorCode: 'G', name: 'Ground', level: 1, maxCapacity: 4 },
    ],
    slots: [
      {
        slotId: 'slot-uuid-1',
        slotCode: 'CarParkingSpace_001',
        floorId: 'floor-1',
        floorCode: 'G',
        zoneCode: 'Zone A',
        supportedVehicleType: 'CAR',
        slotType: 'STANDARD',
        physicalState: 'AVAILABLE',
        reservationState: 'UNRESERVED',
        isEvCharging: false,
        isBookable: null,
        updatedAt: '2026-12-01T09:00:00Z',
        availability: {
          actuallyOccupied: false,
          occupiedAtTarget: false,
          calculation: {
            commercialCommitment: false,
            unpaidCommitment: false,
            advanceProtection: false,
            effectiveAllocation: false,
            fixedBackup: false,
            eligibleAtPoint: true,
            overlay: 'UNRESERVED',
            generallyAvailable: true,
            intervalCompatible: null,
          },
        },
      },
      {
        slotId: 'slot-uuid-2',
        slotCode: 'CarParkingSpace_002',
        floorId: 'floor-1',
        floorCode: 'G',
        zoneCode: 'Zone B',
        supportedVehicleType: 'CAR',
        slotType: 'STANDARD',
        physicalState: 'OCCUPIED',
        reservationState: 'UNRESERVED',
        isEvCharging: false,
        isBookable: null,
        updatedAt: '2026-12-01T09:00:00Z',
        availability: {
          actuallyOccupied: true,
          occupiedAtTarget: true,
          calculation: {
            commercialCommitment: false,
            unpaidCommitment: false,
            advanceProtection: false,
            effectiveAllocation: false,
            fixedBackup: false,
            eligibleAtPoint: false,
            overlay: 'UNRESERVED',
            generallyAvailable: false,
            intervalCompatible: null,
          },
        },
      },
      {
        slotId: 'slot-uuid-3',
        slotCode: 'CarParkingSpace_003',
        floorId: 'floor-1',
        floorCode: 'G',
        zoneCode: 'Zone B',
        supportedVehicleType: 'MOTORCYCLE',
        slotType: 'STANDARD',
        physicalState: 'AVAILABLE',
        reservationState: 'UNRESERVED',
        isEvCharging: false,
        isBookable: null,
        updatedAt: '2026-12-01T09:00:00Z',
        // Visible-only non-CAR row: calculation is null and must fail closed to unknown, never available.
        availability: {
          actuallyOccupied: false,
          occupiedAtTarget: false,
          calculation: null,
        },
      },
      {
        slotId: 'slot-uuid-4',
        slotCode: 'CarParkingSpace_004',
        floorId: 'floor-1',
        floorCode: 'G',
        zoneCode: 'Zone B',
        supportedVehicleType: 'CAR',
        slotType: 'STANDARD',
        physicalState: 'AVAILABLE',
        reservationState: 'BACKUP',
        isEvCharging: false,
        isBookable: null,
        updatedAt: '2026-12-01T09:00:00Z',
        availability: {
          actuallyOccupied: false,
          occupiedAtTarget: false,
          calculation: {
            commercialCommitment: false,
            unpaidCommitment: false,
            advanceProtection: false,
            effectiveAllocation: false,
            fixedBackup: true,
            eligibleAtPoint: true,
            overlay: 'BACKUP',
            generallyAvailable: false,
            intervalCompatible: null,
          },
        },
      },
    ],
    privateAvailability: {
      binding: {
        tenantId: 'tenant-1',
        siteId: 'site-1',
        configurationVersion: 'cfg-1',
        modelAssetRevision: OUTDOOR_REV,
        registeredMappingRevision: MAP_REV,
        category: 'CAR',
        evaluation: { mode: 'current' },
      },
      pointComplete: true,
      stayComplete: false,
      visibleComplete: true,
      g: { quality: 'exact', exact: 1, minimum: 1 },
      w: { quality: 'lowerBound', exact: null, minimum: 0 },
      b: { quality: 'inapplicable', exact: null, minimum: null },
      outcome: 'evaluated',
      reason: null,
      viewGeneration: 'gen-1',
    },
    ...overrides,
  };
}

test('SPARK-407-B: formatAvailabilityMeasure distinguishes exact, lowerBound (incl. minimum=0), unknown, inapplicable, and signed W', () => {
  assert.equal(operationalLayout.formatAvailabilityMeasure({ quality: 'exact', exact: 5, minimum: 5 }), '5');
  assert.equal(operationalLayout.formatAvailabilityMeasure({ quality: 'exact', exact: 0, minimum: 0 }), '0');
  assert.equal(operationalLayout.formatAvailabilityMeasure({ quality: 'exact', exact: -3, minimum: -3 }), '-3');

  const zeroLowerBound = operationalLayout.formatAvailabilityMeasure({
    quality: 'lowerBound',
    exact: null,
    minimum: 0,
  });
  assert.equal(zeroLowerBound, 'At least 0; exact availability unknown');
  assert.notEqual(zeroLowerBound, 'No availability');

  assert.equal(
    operationalLayout.formatAvailabilityMeasure({ quality: 'lowerBound', exact: null, minimum: -2 }),
    'At least -2; exact availability unknown',
  );
  assert.equal(
    operationalLayout.formatAvailabilityMeasure({ quality: 'unknown', exact: null, minimum: null }),
    'Availability unknown',
  );
  assert.equal(
    operationalLayout.formatAvailabilityMeasure({ quality: 'inapplicable', exact: null, minimum: null }),
    'Not applicable',
  );

  assert.equal(operationalLayout.availabilityQualityLabel('exact'), 'Exact');
  assert.equal(operationalLayout.availabilityQualityLabel('lowerBound'), 'Lower bound');
  assert.equal(operationalLayout.availabilityQualityLabel('unknown'), 'Unknown');
  assert.equal(operationalLayout.availabilityQualityLabel('inapplicable'), 'Not applicable');
});

test('SPARK-407-B: visible-only row with calculation=null fails closed to unknown unless occupied', () => {
  assert.deepEqual(
    {
      ...operationalLayout.mapPrivateResourceToSlotAxes({
        actuallyOccupied: false,
        occupiedAtTarget: false,
        calculation: null,
      }),
    },
    { physicalState: 'UNKNOWN', reservationState: null, visualState: 'unknown' },
  );

  assert.deepEqual(
    {
      ...operationalLayout.mapPrivateResourceToSlotAxes({
        actuallyOccupied: true,
        occupiedAtTarget: true,
        calculation: null,
      }),
    },
    { physicalState: 'OCCUPIED', reservationState: null, visualState: 'occupied' },
  );
});

test('SPARK-407-B/C: strict SlotId join ignores swapped slotCode/display labels and array position', () => {
  const operatorApi = loadOperatorApi();
  const projection = makePrivateProjection();
  // Swap slotCodes and reverse order vs a site's slot array; SlotId must still drive the join.
  projection.slots = [
    {
      ...projection.slots[1], // slot-uuid-2 (OCCUPIED)
      slotCode: 'CarParkingSpace_001', // deliberately collides with slot-uuid-1's label
    },
    {
      ...projection.slots[0], // slot-uuid-1 (AVAILABLE)
      slotCode: 'CarParkingSpace_002',
    },
  ];

  const site = operatorApi.siteFromOperationalLayout(projection, 'tenant-1');
  const byId = new Map(site.slots.map(s => [s.id, s]));
  assert.equal(byId.get('slot-uuid-1').physicalState, 'AVAILABLE');
  assert.equal(byId.get('slot-uuid-1').isBookable, true);
  assert.equal(byId.get('slot-uuid-2').physicalState, 'OCCUPIED');
  assert.equal(byId.get('slot-uuid-2').isBookable, false);

  // useLotStatus projectedFor also joins strictly by registered SlotId, not slotCode/label.
  const harness = createReactHarness();
  const useLotStatusMod = loadUseLotStatus(harness);
  const rendered = harness.render(() => useLotStatusMod.useLotStatus(site, '', 'all', { layout: projection }));
  const view1 = rendered.result.slotView({ id: 'slot-uuid-1', number: 'CarParkingSpace_002' });
  const view2 = rendered.result.slotView({ id: 'slot-uuid-2', number: 'CarParkingSpace_001' });
  const viewMissingId = rendered.result.slotView({ id: 'unmatched-slot-id', number: 'CarParkingSpace_001' });

  assert.equal(view1.visualState, 'available');
  assert.equal(view2.visualState, 'occupied');
  assert.equal(viewMissingId.visualState, 'unknown', 'slotCode alone must never resolve availability');
});

test('SPARK-407-B/C: dependency errors, partial degraded reasons, and asset/mapping drift fail closed to neutral without fallback to availableCarSlots/isBookable', () => {
  const operatorApi = loadOperatorApi();

  // 1. Dependency unavailable from backend composer
  const unavailableProjection = makePrivateProjection({
    slots: makePrivateProjection().slots.map(s => ({ ...s, isBookable: true, availability: null })),
    privateAvailability: {
      binding: {
        tenantId: 'tenant-1',
        siteId: 'site-1',
        configurationVersion: 'cfg-1',
        modelAssetRevision: OUTDOOR_REV,
        registeredMappingRevision: MAP_REV,
        category: 'CAR',
        evaluation: { mode: 'current' },
      },
      pointComplete: false,
      stayComplete: false,
      visibleComplete: false,
      g: { quality: 'unknown', exact: null, minimum: null },
      w: { quality: 'unknown', exact: null, minimum: null },
      b: { quality: 'inapplicable', exact: null, minimum: null },
      outcome: 'degraded',
      reason: 'DEPENDENCY_UNAVAILABLE',
      viewGeneration: 'gen-2',
    },
  });

  const unavailableResolved = operationalLayout.resolveLayoutAvailability(unavailableProjection, {
    expectedModelAssetRevision: OUTDOOR_REV,
  });
  assert.equal(unavailableResolved.isNeutral, true);
  assert.equal(unavailableResolved.status, 'unavailable');
  assert.equal(unavailableResolved.g.quality, 'unknown');
  assert.equal(unavailableResolved.w.quality, 'unknown');

  const unavailableSite = operatorApi.siteFromOperationalLayout(unavailableProjection, 'tenant-1');
  assert.ok(unavailableSite.slots.every(s => s.physicalState === 'UNKNOWN' && s.isBookable === false));

  // 2. modelAssetRevision drift against bundled GLB SHA-256
  const assetDriftProjection = makePrivateProjection({
    privateAvailability: {
      ...makePrivateProjection().privateAvailability,
      binding: {
        ...makePrivateProjection().privateAvailability.binding,
        modelAssetRevision: 'glb:sha256:stale-wrong-hash',
      },
    },
  });
  const assetDriftResolved = operationalLayout.resolveLayoutAvailability(assetDriftProjection, {
    expectedModelAssetRevision: OUTDOOR_REV,
  });
  assert.equal(assetDriftResolved.isNeutral, true);
  assert.equal(assetDriftResolved.status, 'drift');
  assert.equal(assetDriftResolved.reason, 'MODEL_ASSET_REVISION_DRIFT');

  const assetDriftSite = operatorApi.siteFromOperationalLayout(assetDriftProjection, 'tenant-1');
  assert.ok(assetDriftSite.slots.every(s => s.physicalState === 'UNKNOWN' && s.isBookable === false));

  // 3. registeredMappingRevision drift
  const mappingDriftResolved = operationalLayout.resolveLayoutAvailability(makePrivateProjection(), {
    expectedModelAssetRevision: OUTDOOR_REV,
    expectedRegisteredMappingRevision: 'map:sha256:different',
  });
  assert.equal(mappingDriftResolved.isNeutral, true);
  assert.equal(mappingDriftResolved.status, 'drift');
  assert.equal(mappingDriftResolved.reason, 'REGISTERED_MAPPING_REVISION_DRIFT');

  // 4. Non-fatal degraded evidence (e.g. REGISTERED_INCOMPLETE with certified lowerBound) still displays measures
  const partialDegraded = makePrivateProjection({
    privateAvailability: {
      ...makePrivateProjection().privateAvailability,
      pointComplete: false,
      g: { quality: 'lowerBound', exact: null, minimum: 1 },
      w: { quality: 'lowerBound', exact: null, minimum: 0 },
      outcome: 'degraded',
      reason: 'REGISTERED_INCOMPLETE',
    },
  });
  const partialResolved = operationalLayout.resolveLayoutAvailability(partialDegraded, {
    expectedModelAssetRevision: OUTDOOR_REV,
  });
  assert.equal(partialResolved.isNeutral, false);
  assert.equal(partialResolved.status, 'degraded');
  assert.equal(partialResolved.reason, 'REGISTERED_INCOMPLETE');
  assert.equal(
    operationalLayout.formatAvailabilityMeasure(partialResolved.w),
    'At least 0; exact availability unknown',
  );
});

test('SPARK-407-B/C: whole-site availabilitySummary stays invariant across zone/floor filters in useLotStatus', () => {
  const operatorApi = loadOperatorApi();
  const projection = makePrivateProjection();
  const site = operatorApi.siteFromOperationalLayout(projection, 'tenant-1');

  const harness = createReactHarness();
  const useLotStatusMod = loadUseLotStatus(harness);

  let rendered = harness.render(() =>
    useLotStatusMod.useLotStatus(site, '', 'all', {
      layout: projection,
      expectedModelAssetRevision: OUTDOOR_REV,
    }),
  );
  assert.equal(rendered.result.filteredSlots.length, 4);
  const fullG = rendered.result.availabilitySummary.g;
  const fullW = rendered.result.availabilitySummary.w;

  rendered.result.setSelectedZone('zone:floor-1:Zone A');
  rendered = harness.render(() =>
    useLotStatusMod.useLotStatus(site, '', 'all', {
      layout: projection,
      expectedModelAssetRevision: OUTDOOR_REV,
    }),
  );
  assert.equal(rendered.result.filteredSlots.length, 1);
  assert.deepEqual(rendered.result.availabilitySummary.g, fullG);
  assert.deepEqual(rendered.result.availabilitySummary.w, fullW);
});

test('SPARK-407-B/C: Parking3DViewer joins strictly by SlotId and LotStatus omits futurePoint UI without false comments', () => {
  const viewerSource = fs.readFileSync(
    path.join(__dirname, '../../FE/src/components/3d/Parking3DViewer.tsx'),
    'utf8',
  );
  const lotStatusSource = fs.readFileSync(
    path.join(__dirname, '../../FE/src/roles/operator/parking-lot/LotStatus.tsx'),
    'utf8',
  );

  // Parking3DViewer layoutSlots must index strictly by slot.slotId, never mesh.name/slotCode
  assert.match(viewerSource, /map\.set\(slot\.slotId,\s*slot\)/);
  assert.doesNotMatch(viewerSource, /layoutSlots\.get\(mesh\.name/);
  assert.doesNotMatch(viewerSource, /layoutSlots\.get\(targetMesh\.name/);
  assert.doesNotMatch(viewerSource, /layoutSlots\.get\(slotData\.number\)/);

  // LotStatus renders Site CAR Availability without fallback to availableCarSlots/isBookable or futurePoint UI
  assert.match(lotStatusSource, /Site CAR Availability/);
  assert.match(lotStatusSource, /formatAvailabilityMeasure/);
  assert.doesNotMatch(lotStatusSource, /availableCarSlots/);
  assert.doesNotMatch(lotStatusSource, /futurePoint/);
  assert.doesNotMatch(lotStatusSource, /No availability/);
});

test('SPARK-407-B/C: ResourceAvailabilityCalculationDto keeps calculation booleans nullable and treats null as unknown without coercing to false', () => {
  const operationalLayoutSource = fs.readFileSync(
    path.join(__dirname, '../../FE/src/lib/operationalLayout.ts'),
    'utf8',
  );
  const dtoBlockMatch = operationalLayoutSource.match(
    /export interface ResourceAvailabilityCalculationDto \{([\s\S]*?)\}/,
  );
  assert.ok(dtoBlockMatch, 'ResourceAvailabilityCalculationDto interface must exist');
  const dtoBlock = dtoBlockMatch[1];

  for (const field of [
    'commercialCommitment',
    'unpaidCommitment',
    'advanceProtection',
    'effectiveAllocation',
    'fixedBackup',
    'eligibleAtPoint',
    'generallyAvailable',
    'intervalCompatible',
  ]) {
    assert.match(
      dtoBlock,
      new RegExp(`${field}:\\s*boolean\\s*\\|\\s*null`),
      `${field} must be typed as boolean | null`,
    );
  }

  // Partial evidence: eligibleAtPoint = null must map fail-closed to UNKNOWN, never UNAVAILABLE (false).
  assert.deepEqual(
    {
      ...operationalLayout.mapPrivateResourceToSlotAxes({
        actuallyOccupied: false,
        occupiedAtTarget: null,
        calculation: {
          commercialCommitment: null,
          unpaidCommitment: null,
          advanceProtection: null,
          effectiveAllocation: null,
          fixedBackup: null,
          eligibleAtPoint: null,
          overlay: 'UNRESERVED',
          generallyAvailable: null,
          intervalCompatible: null,
        },
      }),
    },
    { physicalState: 'UNKNOWN', reservationState: null, visualState: 'unknown' },
  );

  // Eligible at point with UNRESERVED overlay but generallyAvailable = null -> UNKNOWN (never available/false-unavailable).
  assert.deepEqual(
    {
      ...operationalLayout.mapPrivateResourceToSlotAxes({
        actuallyOccupied: false,
        occupiedAtTarget: false,
        calculation: {
          commercialCommitment: null,
          unpaidCommitment: null,
          advanceProtection: null,
          effectiveAllocation: null,
          fixedBackup: null,
          eligibleAtPoint: true,
          overlay: 'UNRESERVED',
          generallyAvailable: null,
          intervalCompatible: null,
        },
      }),
    },
    { physicalState: 'UNKNOWN', reservationState: null, visualState: 'unknown' },
  );

  // Physically occupied still maps to OCCUPIED even when all calculation booleans are null.
  assert.deepEqual(
    {
      ...operationalLayout.mapPrivateResourceToSlotAxes({
        actuallyOccupied: true,
        occupiedAtTarget: null,
        calculation: {
          commercialCommitment: null,
          unpaidCommitment: null,
          advanceProtection: null,
          effectiveAllocation: null,
          fixedBackup: null,
          eligibleAtPoint: null,
          overlay: null,
          generallyAvailable: null,
          intervalCompatible: null,
        },
      }),
    },
    { physicalState: 'OCCUPIED', reservationState: null, visualState: 'occupied' },
  );

  // operatorApi siteFromOperationalLayout also never falls back or treats null generallyAvailable as bookable.
  const operatorApi = loadOperatorApi();
  const partialSite = operatorApi.siteFromOperationalLayout(
    makePrivateProjection({
      slots: [
        {
          slotId: 'slot-uuid-null-calc',
          slotCode: 'CarParkingSpace_010',
          floorId: 'floor-1',
          floorCode: 'G',
          zoneCode: 'Zone A',
          supportedVehicleType: 'CAR',
          slotType: 'STANDARD',
          physicalState: 'AVAILABLE',
          reservationState: 'UNRESERVED',
          isEvCharging: false,
          isBookable: null,
          updatedAt: '2026-12-01T09:00:00Z',
          availability: {
            actuallyOccupied: false,
            occupiedAtTarget: false,
            calculation: {
              commercialCommitment: null,
              unpaidCommitment: null,
              advanceProtection: null,
              effectiveAllocation: null,
              fixedBackup: null,
              eligibleAtPoint: null,
              overlay: null,
              generallyAvailable: null,
              intervalCompatible: null,
            },
          },
        },
      ],
    }),
    'tenant-1',
  );
  assert.equal(partialSite.slots.length, 1);
  assert.equal(partialSite.slots[0].physicalState, 'UNKNOWN');
  assert.equal(partialSite.slots[0].isBookable, false);
});
