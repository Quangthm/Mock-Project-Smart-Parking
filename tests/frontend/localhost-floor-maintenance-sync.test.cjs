const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');
const ts = require('../../FE/node_modules/typescript');

const read = file => fs.readFileSync(path.join(__dirname, '../../FE/src', file), 'utf8');
function evaluate(source, globals = {}) {
  const js = ts.transpileModule(source, {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
  }).outputText;
  const context = { exports: {}, ...globals };
  vm.runInNewContext(js, context);
  return context.exports;
}
const rules = evaluate(read('lib/structureRules.ts'));

test('registration resolves each mesh floor with aliases, boundaries, FLOOR priority and fallback', () => {
  const units = [
    { id: 'zone-b1', name: 'B1', type: 'ZONE' },
    { id: 'b10', name: 'Tầng B10', type: 'FLOOR' },
    { id: 'b1', name: 'Tầng B1', type: 'FLOOR' },
    { id: 'b2', name: 'FLOOR_B2', type: 'FLOOR' },
    { id: 'g', name: 'Tầng trệt', type: 'FLOOR' },
    { id: 'l10', name: 'L10', type: 'FLOOR' },
    { id: 'l1', name: 'Tầng 1', type: 'FLOOR' },
  ];
  for (const [mesh, id] of [
    ['B1_CAR_009', 'b1'], ['B2_CAR_017', 'b2'], ['car_b2_017', 'b2'],
    ['CAR_G_001', 'g'], ['G_001', 'g'], ['GROUND_001', 'g'],
    ['CAR_L1_001', 'l1'], ['L1_CAR_001', 'l1'], ['F1_CAR_001', 'l1'],
    ['CarParkingSpace_01', 'fallback'], ['B3_CAR_001', 'fallback'],
  ]) assert.equal(rules.resolveRegistrationUnitId(mesh, units, 'fallback'), id, mesh);
  assert.equal(rules.resolveRegistrationUnitId('B1_CAR_009', [units[1]], 'fallback'), 'fallback');
  assert.equal(rules.resolveRegistrationUnitId('CAR_L1_001', [units[5]], 'fallback'), 'fallback');
  for (const name of ['L1', 'F1', 'Tầng 1', 'Floor 1', 'Level 1']) {
    assert.equal(rules.resolveRegistrationUnitId('CAR_L1_001', [{ id: 'one', name, type: 'FLOOR' }], ''), 'one');
  }
  for (const name of ['G', 'GROUND', 'Tầng trệt', 'Tầng G']) {
    assert.equal(rules.resolveRegistrationUnitId('CAR_G_001', [{ id: 'ground', name, type: 'FLOOR' }], ''), 'ground');
  }
  const panel = read('roles/owner/structure/SlotRegistrationPanel.tsx');
  assert.match(panel, /resolveRegistrationUnitId\(item\.name, units, unitId\)/);
  assert.match(panel, /unitId: targetUnitId/);
});

const now = Date.parse('2026-12-02T08:00:00Z');
const active = {
  start: '2026-12-02T08:00:00Z', end: '2026-12-02T09:00:00Z', enforcementState: 'acknowledged',
};
const slot = { id: 's1', unitId: 'block' };
const units = new Map([
  ['block', { id: 'block', parentId: 'zone' }],
  ['zone', { id: 'zone', parentId: 'floor' }],
  ['floor', { id: 'floor', parentId: null }],
]);
test('live maintenance derives SITE, UNIT descendants and SLOT scope from IDs', () => {
  for (const scope of [{}, { unitId: 'block' }, { unitId: 'zone' }, { unitId: 'floor' }, { slotId: 's1' }]) {
    assert.equal(rules.isSlotCoveredByLiveMaintenance(slot, [{ ...active, ...scope }], units, now), true);
  }
  for (const scope of [{ unitId: 'other' }, { slotId: 'other' }, { unitId: 'floor', slotId: 'other' }]) {
    assert.equal(rules.isSlotCoveredByLiveMaintenance(slot, [{ ...active, ...scope }], units, now), false);
  }
  const cycle = new Map([['block', { parentId: 'zone' }], ['zone', { parentId: 'block' }]]);
  assert.equal(rules.isSlotCoveredByLiveMaintenance(slot, [{ ...active, unitId: 'other' }], cycle, now), false);
});

test('maintenance excludes pending, cancelled, invalid and out-of-range windows with half-open boundaries', () => {
  for (const patch of [
    { enforcementState: 'pending' }, { enforcementState: 'failed' },
    { cancelledAt: active.start }, { cancelledAt: '' },
    { start: 'invalid' }, { end: 'invalid' },
    { start: active.end }, { end: active.start },
  ]) assert.equal(rules.isSlotCoveredByLiveMaintenance(slot, [{ ...active, ...patch }], units, now), false);
  assert.equal(rules.isSlotCoveredByLiveMaintenance(slot, [active], units, now), true);
  assert.equal(rules.isSlotCoveredByLiveMaintenance(slot, [active], units, Date.parse(active.end)), false);
  assert.equal(rules.isSlotCoveredByLiveMaintenance(slot, [active], units, NaN), false);
});

// Execute the actual component functions/memo without WebGL or JSX. AST selection
// fails if the production call path disappears, rather than duplicating its logic.
function declarations(file, names) {
  const source = read(file);
  const ast = ts.createSourceFile(file, source, ts.ScriptTarget.Latest, true, ts.ScriptKind.TSX);
  const found = new Map();
  function visit(node) {
    if ((ts.isFunctionDeclaration(node) || ts.isVariableDeclaration(node)) && names.includes(node.name?.text)) {
      found.set(node.name.text, ts.isVariableDeclaration(node) ? `const ${node.getText(ast)};` : node.getText(ast));
    }
    ts.forEachChild(node, visit);
  }
  visit(ast);
  for (const name of names) assert.ok(found.has(name), `Missing production declaration ${name}`);
  return names.map(name => found.get(name)).join('\n');
}

test('Owner modelSlots applies live scope overlay and preserves OCCUPIED and UNAVAILABLE', () => {
  const code = declarations('roles/owner/structure/ParkingStructure.tsx', ['ACTIVE_OPERATIONAL_SET', 'slotAxes', 'modelSlots']);
  const base = { ...slot, code: 'CAR_001', operationalStatus: 'ACTIVE', isPhysicallyOccupied: false, reservationState: 'NONE' };
  for (const scope of [{}, { unitId: 'floor' }, { slotId: 's1' }]) {
    const result = evaluate(`${code}\nexports.slots = modelSlots;`, {
      slots: [base, { ...base, id: 'occupied', isPhysicallyOccupied: true }, { ...base, id: 'blocked', operationalStatus: 'BLOCKED' }],
      structure: { serviceState: { windows: [{ ...active, ...scope }] } },
      unitById: units, isSlotCoveredByLiveMaintenance: rules.isSlotCoveredByLiveMaintenance,
      Date: { now: () => now }, useMemo: fn => fn(),
    }).slots;
    assert.equal(result[0].physicalState, 'MAINTENANCE');
    assert.equal(result[0].status, 'maintenance');
    assert.equal(result[1].physicalState, 'OCCUPIED');
    assert.equal(result[2].physicalState, 'UNAVAILABLE');
  }
  for (const patch of [{ enforcementState: 'pending' }, { cancelledAt: active.start }, { end: active.start }]) {
    const result = evaluate(`${code}\nexports.slots = modelSlots;`, {
      slots: [base], structure: { serviceState: { windows: [{ ...active, ...patch }] } }, unitById: units,
      isSlotCoveredByLiveMaintenance: rules.isSlotCoveredByLiveMaintenance,
      Date: { now: () => now }, useMemo: fn => fn(),
    }).slots;
    assert.equal(result[0].physicalState, 'AVAILABLE');
  }
});

test('3D neutral rendering preserves projected or fallback maintenance/unavailable and clears reservations', () => {
  const code = declarations('components/3d/Parking3DViewer.tsx', ['viewerSlotFor', 'withProjectedState', 'resolveMeshVisualSlot']);
  const resolve = evaluate(`${code}\nexports.resolve = resolveMeshVisualSlot;`).resolve;
  for (const physicalState of ['AVAILABLE', 'OCCUPIED', 'UNKNOWN', 'MAINTENANCE', 'UNAVAILABLE']) {
    const expected = ['MAINTENANCE', 'UNAVAILABLE'].includes(physicalState) ? physicalState : 'UNKNOWN';
    for (const projected of [false, true]) {
      const bound = { id: 's1', physicalState: projected ? 'AVAILABLE' : physicalState, reservationState: 'RESERVED' };
      const layout = new Map(projected ? [['s1', { physicalState, reservationState: 'BACKUP' }]] : []);
      const result = resolve({ name: 'mesh' }, bound, layout, null, true);
      assert.equal(result.physicalState, expected);
      assert.equal(result.reservationState, null);
    }
  }
  assert.equal(resolve({ name: 'mesh' }, null, new Map(), null, true).physicalState, 'UNKNOWN');
});
