'use strict';

// Tests for the 4 localhost FE bugfixes:
// Fix 1: resolveRegistrationUnitId resolves per-mesh floor unitId (B1_*, B2_*, G, L1_*, fallback)
// Fix 2: Operator 3D & useLotStatus preserve MAINTENANCE and UNAVAILABLE when .3b is neutral
// Fix 3: Owner ParkingStructure projects live acknowledged maintenance windows onto modelSlots
// Fix 4: SlotCompatibilityDialog adds Unit (Floor / Zone / Block) reassignment via moveSlot

const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const ts = require('../../FE/node_modules/typescript');

function transpileAndRun(relativePath, imports = {}, globals = {}) {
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
    module: { exports: {} },
    console,
    Date,
    Error,
    Map,
    Set,
    RegExp,
    Promise,
    JSON,
    URL: { createObjectURL: () => 'blob:test' },
    ...globals,
    require(name) {
      if (name in imports) return imports[name];
      throw new Error(`Unexpected import '${name}' in ${relativePath}`);
    },
  };
  context.module.exports = context.exports;
  vm.runInNewContext(js, context);
  return context.module.exports;
}

function createReactHarness() {
  const state = [];
  const refs = [];
  let cursor = 0;
  let currentEffects = null;

  const react = {
    useId: () => ':test-id:',
    useState(initial) {
      const index = cursor++;
      if (!(index in state)) {
        state[index] = typeof initial === 'function' ? initial() : initial;
      }
      return [
        state[index],
        (value) => {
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

// ---------------------------------------------------------------------------
// Fix 1 — SlotRegistrationPanel per-mesh floor unit resolution
// ---------------------------------------------------------------------------

test('Fix 1: resolveRegistrationUnitId maps B1/B2/G/L1 prefixes to matching floor units and falls back otherwise', () => {
  const structureRules = transpileAndRun('lib/structureRules.ts');

  const undergroundUnits = [
    { id: 'unit-b1', type: 'FLOOR', name: 'Tầng B1' },
    { id: 'unit-b2', type: 'FLOOR', name: 'Tầng B2' },
    { id: 'unit-zone', type: 'ZONE', name: 'Zone A' },
  ];

  assert.equal(structureRules.resolveRegistrationUnitId('B1_CAR_009', undergroundUnits, 'unit-b2'), 'unit-b1');
  assert.equal(structureRules.resolveRegistrationUnitId('B1_EV_CAR_001', undergroundUnits, 'unit-b2'), 'unit-b1');
  assert.equal(structureRules.resolveRegistrationUnitId('B2_CAR_017', undergroundUnits, 'unit-b1'), 'unit-b2');
  assert.equal(structureRules.resolveRegistrationUnitId('CarParkingSpace_001', undergroundUnits, 'unit-b2'), 'unit-b2');

  const multiStoreyUnits = [
    { id: 'floor-g', type: 'FLOOR', name: 'Ground' },
    { id: 'floor-l1', type: 'FLOOR', name: 'L1' },
    { id: 'floor-l2', type: 'FLOOR', name: 'L2' },
  ];

  assert.equal(structureRules.resolveRegistrationUnitId('CAR_G_001', multiStoreyUnits, 'floor-l2'), 'floor-g');
  assert.equal(structureRules.resolveRegistrationUnitId('CAR_L1_005', multiStoreyUnits, 'floor-g'), 'floor-l1');
  assert.equal(structureRules.resolveRegistrationUnitId('MOTO_L2_002', multiStoreyUnits, 'floor-g'), 'floor-l2');

  const source = fs.readFileSync(
    path.join(__dirname, '../../FE/src/roles/owner/structure/SlotRegistrationPanel.tsx'),
    'utf8',
  );
  assert.match(source, /resolveRegistrationUnitId\(\s*item\.name,\s*units,\s*unitId\s*\)/);
  assert.match(source, /unitId:\s*targetUnitId/);
});

// ---------------------------------------------------------------------------
// Fix 2 — Operator 3D & useLotStatus preserve MAINTENANCE / UNAVAILABLE when neutral
// ---------------------------------------------------------------------------

test('Fix 2: useLotStatus and operatorApi preserve MAINTENANCE and UNAVAILABLE when .3b is neutral', () => {
  const operationalLayout = transpileAndRun('lib/operationalLayout.ts');
  const parking3DConfig = transpileAndRun('lib/3d/parking3DConfig.ts');
  const store = { init: () => {}, getLots: () => [] };
  const noop = () => {};
  const parkingApi = { operatorsApi: {}, parkingApi: { operationalLayout: async () => null } };
  const operatorApi = transpileAndRun('lib/operatorApi.ts', {
    './authApi': { request: async () => { throw new Error('unexpected HTTP'); } },
    './operatorCheckoutReturn': { operatorCheckoutReturnUrls: () => ({}) },
    './store': { store },
    './3d/ownerModelStorage': { loadOwnerModelUrl: async () => null },
    './parkingApi': parkingApi,
    './operationalLayout': operationalLayout,
    './3d/parking3DConfig': parking3DConfig,
    './types': {},
  });

  const windowStub = {
    setInterval: () => 1,
    clearInterval: noop,
    addEventListener: noop,
    removeEventListener: noop,
  };
  const documentStub = {
    visibilityState: 'visible',
    addEventListener: noop,
    removeEventListener: noop,
  };
  const harness = createReactHarness();
  const useLotStatusMod = transpileAndRun(
    'roles/operator/parking-lot/useLotStatus.ts',
    {
      react: harness.react,
      '../../../lib/operationalLayout': operationalLayout,
      '../../../lib/operatorApi': {
        ...operatorApi,
        reservationApi: {
          listParkingSessions: async () => [],
          scanParkingSession: async () => ({}),
        },
      },
      '../../../lib/authApi': { AuthApiError: class AuthApiError extends Error {} },
      '../../../lib/operatorRealtimeResources': {
        invalidateOperatorGateResources: noop,
        invalidateOperatorParkingSessions: noop,
        registerOperatorSiteMeta: noop,
        reconcileOperatorLayout: async () => ({
          data: null,
          outcome: 'synced',
          syncedAt: Date.now(),
          stale: false,
        }),
        subscribeOperatorLayout: () => noop,
        subscribeOperatorParkingSessions: () => noop,
      },
      '../../../lib/operatorLayoutLive': {},
      '../../../lib/types': {},
    },
    { window: windowStub, document: documentStub },
  );

  const degradedProjection = {
    projectionVersion: '1.3.0',
    siteId: 'site-1',
    siteCode: 'HQ',
    siteName: 'DEMO-HQ',
    lotType: 'outdoor',
    modelFileName: 'outdoor_parking_lot.glb',
    generatedAt: new Date().toISOString(),
    isFresh: true,
    stalenessThresholdSeconds: 60,
    metrics: {
      totalPhysicalCapacity: 4,
      occupiedCount: 1,
      reservedCount: 0,
      availableCarSlots: 99,
      motorcycleCapacity: { total: 0, occupied: 0, reserved: 0, available: 0 },
    },
    floors: [{ floorId: 'f1', floorCode: 'G', name: 'Ground', level: 1, maxCapacity: 4 }],
    slots: [
      {
        slotId: 's-avail', slotCode: 'CarParkingSpace_001', floorId: 'f1', floorCode: 'G', zoneCode: 'Zone A',
        supportedVehicleType: 'CAR', slotType: 'STANDARD', physicalState: 'AVAILABLE', reservationState: 'UNRESERVED',
        isEvCharging: false, isBookable: true, updatedAt: new Date().toISOString(),
      },
      {
        slotId: 's-occ', slotCode: 'CarParkingSpace_002', floorId: 'f1', floorCode: 'G', zoneCode: 'Zone A',
        supportedVehicleType: 'CAR', slotType: 'STANDARD', physicalState: 'OCCUPIED', reservationState: 'UNRESERVED',
        isEvCharging: false, isBookable: false, updatedAt: new Date().toISOString(),
      },
      {
        slotId: 's-maint', slotCode: 'CarParkingSpace_003', floorId: 'f1', floorCode: 'G', zoneCode: 'Zone A',
        supportedVehicleType: 'CAR', slotType: 'STANDARD', physicalState: 'MAINTENANCE', reservationState: 'UNRESERVED',
        isEvCharging: false, isBookable: false, updatedAt: new Date().toISOString(),
      },
      {
        slotId: 's-unavail', slotCode: 'CarParkingSpace_004', floorId: 'f1', floorCode: 'G', zoneCode: 'Zone A',
        supportedVehicleType: 'CAR', slotType: 'STANDARD', physicalState: 'UNAVAILABLE', reservationState: 'UNRESERVED',
        isEvCharging: false, isBookable: false, updatedAt: new Date().toISOString(),
      },
    ],
    privateAvailability: {
      binding: {
        tenantId: 't1',
        siteId: 'site-1',
        configurationVersion: 'cfg-1',
        modelAssetRevision: parking3DConfig.PARKING_MODEL_ASSET_REVISIONS['outdoor_parking_lot.glb'],
        registeredMappingRevision: 'map-1',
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
      viewGeneration: 'gen-1',
    },
  };

  const site = operatorApi.siteFromOperationalLayout(degradedProjection, 't1');
  const rendered = harness.render(() =>
    useLotStatusMod.useLotStatus(site, '', 'all', { layout: degradedProjection }),
  );

  assert.equal(rendered.result.availabilitySummary.isNeutral, true);
  assert.equal(rendered.result.counts.unknown, 2, 'AVAILABLE and OCCUPIED neutralize to unknown');
  assert.equal(rendered.result.counts.maintenance, 1, 'MAINTENANCE KPI must remain 1 when .3b is neutral');
  assert.equal(rendered.result.counts.unavailable, 1, 'UNAVAILABLE must remain 1 when .3b is neutral');
  assert.equal(rendered.result.counts.available, 0);

  const slotById = new Map(rendered.result.allSlots.map((s) => [s.id, s]));
  assert.equal(slotById.get('s-avail').physicalState, 'UNKNOWN');
  assert.equal(slotById.get('s-occ').physicalState, 'UNKNOWN');
  assert.equal(slotById.get('s-maint').physicalState, 'MAINTENANCE');
  assert.equal(slotById.get('s-maint').status, 'maintenance');
  assert.equal(slotById.get('s-unavail').physicalState, 'UNAVAILABLE');

  assert.equal(rendered.result.slotView(slotById.get('s-maint')).visualState, 'maintenance');
  assert.equal(rendered.result.slotView(slotById.get('s-unavail')).visualState, 'unavailable');
  assert.equal(rendered.result.slotView(slotById.get('s-avail')).visualState, 'unknown');

  const viewerSource = fs.readFileSync(
    path.join(__dirname, '../../FE/src/components/3d/Parking3DViewer.tsx'),
    'utf8',
  );
  assert.match(
    viewerSource,
    /const projected = layoutSlots\.get\(slotData\.id\)\s*if \(isAvailabilityNeutral\) \{[\s\S]*structural === "MAINTENANCE" \|\| structural === "UNAVAILABLE"/,
  );
});

// ---------------------------------------------------------------------------
// Fix 3 — Owner 3D Model projects live MAINTENANCE from serviceState.windows
// ---------------------------------------------------------------------------

test('Fix 3: isSlotCoveredByLiveMaintenance matches active acknowledged SITE/UNIT/SLOT windows and ParkingStructure wires it into modelSlots', () => {
  const structureRules = transpileAndRun('lib/structureRules.ts');
  const unitById = new Map([
    ['floor-b1', { id: 'floor-b1', parentId: null }],
    ['zone-b1-a', { id: 'zone-b1-a', parentId: 'floor-b1' }],
    ['floor-b2', { id: 'floor-b2', parentId: null }],
  ]);

  const slotInZone = { id: 'slot-b1-1', unitId: 'zone-b1-a' };
  const slotOnB2 = { id: 'slot-b2-1', unitId: 'floor-b2' };
  const now = Date.parse('2026-12-02T12:00:00Z');

  // Pending or cancelled or out-of-window must not mark maintenance
  const inactiveWindows = [
    {
      scope: 'SITE', unitId: null, slotId: null,
      start: '2026-12-02T11:00:00Z', end: '2026-12-02T13:00:00Z',
      enforcementState: 'pending', cancelledAt: null,
    },
    {
      scope: 'SITE', unitId: null, slotId: null,
      start: '2026-12-02T11:00:00Z', end: '2026-12-02T13:00:00Z',
      enforcementState: 'acknowledged', cancelledAt: '2026-12-02T11:30:00Z',
    },
    {
      scope: 'SITE', unitId: null, slotId: null,
      start: '2026-12-02T10:00:00Z', end: '2026-12-02T12:00:00Z', // half-open excludes end
      enforcementState: 'acknowledged', cancelledAt: null,
    },
  ];
  assert.equal(structureRules.isSlotCoveredByLiveMaintenance(slotInZone, inactiveWindows, unitById, now), false);

  // UNIT window on parent floor covers child zone slot, not B2 slot
  const unitWindow = [
    {
      scope: 'UNIT', unitId: 'floor-b1', slotId: null,
      start: '2026-12-02T11:00:00Z', end: '2026-12-02T13:00:00Z',
      enforcementState: 'acknowledged', cancelledAt: null,
    },
  ];
  assert.equal(structureRules.isSlotCoveredByLiveMaintenance(slotInZone, unitWindow, unitById, now), true);
  assert.equal(structureRules.isSlotCoveredByLiveMaintenance(slotOnB2, unitWindow, unitById, now), false);

  // SLOT window covers matching slot only
  const slotWindow = [
    {
      scope: 'SLOT', unitId: 'floor-b2', slotId: 'slot-b2-1',
      start: '2026-12-02T11:00:00Z', end: '2026-12-02T13:00:00Z',
      enforcementState: 'acknowledged', cancelledAt: null,
    },
  ];
  assert.equal(structureRules.isSlotCoveredByLiveMaintenance(slotInZone, slotWindow, unitById, now), false);
  assert.equal(structureRules.isSlotCoveredByLiveMaintenance(slotOnB2, slotWindow, unitById, now), true);

  // SITE window covers all
  const siteWindow = [
    {
      scope: 'SITE', unitId: null, slotId: null,
      start: '2026-12-02T11:00:00Z', end: '2026-12-02T13:00:00Z',
      enforcementState: 'acknowledged', cancelledAt: null,
    },
  ];
  assert.equal(structureRules.isSlotCoveredByLiveMaintenance(slotOnB2, siteWindow, unitById, now), true);

  const psSource = fs.readFileSync(
    path.join(__dirname, '../../FE/src/roles/owner/structure/ParkingStructure.tsx'),
    'utf8',
  );
  assert.match(psSource, /isSlotCoveredByLiveMaintenance\(slot,\s*windows,\s*unitById,\s*nowMs\)/);
  assert.match(psSource, /axes\.physicalState !== "OCCUPIED"\s*&&\s*axes\.physicalState !== "UNAVAILABLE"/);
  assert.match(psSource, /physicalState:\s*"MAINTENANCE"/);
});

// ---------------------------------------------------------------------------
// Fix 4 — SlotCompatibilityDialog Unit reassignment via moveSlot
// ---------------------------------------------------------------------------

test('Fix 4: SlotCompatibilityDialog renders Unit selector and invokes moveSlot when unit changes', async () => {
  const psSource = fs.readFileSync(
    path.join(__dirname, '../../FE/src/roles/owner/structure/ParkingStructure.tsx'),
    'utf8',
  );
  assert.match(
    psSource,
    /<SlotCompatibilityDialog[\s\S]*units=\{units\}/,
    'ParkingStructure must pass units to SlotCompatibilityDialog',
  );

  const structureRules = transpileAndRun('lib/structureRules.ts');
  const editCalls = [];

  function createElement(type, props, ...children) {
    return { type, props: { ...(props || {}), children } };
  }

  function findNodes(node, predicate, out = []) {
    if (!node || typeof node !== 'object') return out;
    if (predicate(node)) out.push(node);
    const ch = node.props?.children;
    if (Array.isArray(ch)) {
      for (const c of ch) {
        if (Array.isArray(c)) c.forEach((x) => findNodes(x, predicate, out));
        else findNodes(c, predicate, out);
      }
    } else if (ch) {
      findNodes(ch, predicate, out);
    }
    return out;
  }

  const units = [
    { id: 'floor-b1', parentId: null, name: 'Tầng B1', type: 'FLOOR', maxCapacity: 24 },
    { id: 'floor-b2', parentId: null, name: 'Tầng B2', type: 'FLOOR', maxCapacity: 24 },
  ];
  const slot = {
    id: 'slot-b1-009',
    unitId: 'floor-b2',
    code: 'B1_CAR_009',
    vehicleType: 'CAR',
    vehicleTypes: ['CAR'],
    primaryVehicleType: 'CAR',
    type: 'STANDARD',
    operationalStatus: 'OPERATIONAL',
    isPhysicallyOccupied: false,
    reservationState: null,
  };

  let changedCount = 0;
  let closedCount = 0;

  const dialogHarness = createReactHarness();
  dialogHarness.react.createElement = createElement;
  const dialogModInteractive = transpileAndRun(
    'roles/owner/structure/SlotCompatibilityDialog.tsx',
    {
      react: dialogHarness.react,
      '../../../components/ui/Modal': {
        Modal: (props) => createElement('Modal', props),
      },
      '../../../components/ui/RoundedSelect': {
        RoundedSelect: (props) => createElement('RoundedSelect', props),
      },
      '../../../lib/parkingApi': {
        parkingApi: {
          edit: async (siteId, body) => {
            editCalls.push({ siteId, body });
          },
        },
      },
      '../../../lib/structureRules': structureRules,
      './StructureFeedback': { StructureFeedback: () => null },
    },
    { React: { createElement } },
  );

  let rendered = dialogHarness.render(() =>
    dialogModInteractive.SlotCompatibilityDialog({
      siteId: 'site-1',
      slot,
      units,
      onClose: () => { closedCount++; },
      onChanged: () => { changedCount++; },
    }),
  );

  const selects = findNodes(rendered.result, (n) => typeof n.type === 'function' && n.type.name === 'RoundedSelect');
  assert.ok(selects.length >= 2, 'Expected Unit RoundedSelect + Primary RoundedSelect');
  const unitSelect = selects[0];
  assert.equal(unitSelect.props.value, 'floor-b2');

  // Change only unit -> floor-b1
  unitSelect.props.onChange({ target: { value: 'floor-b1' } });
  rendered = dialogHarness.render(() =>
    dialogModInteractive.SlotCompatibilityDialog({
      siteId: 'site-1',
      slot,
      units,
      onClose: () => { closedCount++; },
      onChanged: () => { changedCount++; },
    }),
  );

  const formNode = findNodes(rendered.result, (n) => n.type === 'form')[0];
  await formNode.props.onSubmit({ preventDefault: () => {} });

  // Only moveSlot should be called when only unit changed (no redundant configureSlot)
  assert.equal(editCalls.length, 1);
  assert.deepEqual(JSON.parse(JSON.stringify(editCalls[0])), {
    siteId: 'site-1',
    body: {
      action: 'moveSlot',
      resourceId: 'slot-b1-009',
      unitId: 'floor-b1',
      code: 'B1_CAR_009',
    },
  });
  assert.equal(changedCount, 1);
  assert.equal(closedCount, 1);

  const dialogSource = fs.readFileSync(
    path.join(__dirname, '../../FE/src/roles/owner/structure/SlotCompatibilityDialog.tsx'),
    'utf8',
  );
  assert.match(dialogSource, /Save compatibility/);
  assert.match(dialogSource, /Unit \(Floor \/ Zone \/ Block\)/);
});
