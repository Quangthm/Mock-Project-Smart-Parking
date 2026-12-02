'use strict';

// SPARK-399 (narrow explicit maintenance scope metadata) + SPARK-406 FE (boundary timer retirement)

const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const ts = require('../../FE/node_modules/typescript');

function loadModule(relativePath) {
  const fullPath = path.join(__dirname, '../../FE/src', relativePath);
  const source = fs
    .readFileSync(fullPath, 'utf8')
    .replace(/import\.meta\.env\.\w+/g, 'undefined');
  const js = ts.transpileModule(source, {
    compilerOptions: {
      module: ts.ModuleKind.CommonJS,
      target: ts.ScriptTarget.ES2022,
    },
  }).outputText;
  const context = {
    exports: {},
    Date,
    Error,
    Map,
    Set,
    require(name) {
      throw new Error(`Unexpected import '${name}' in ${relativePath}`);
    },
  };
  vm.runInNewContext(js, context);
  return context.exports;
}

const rules = loadModule('lib/structureRules.ts');
const layout = loadModule('lib/operationalLayout.ts');

const units = [
  { id: 'floor-1', type: 'FLOOR', name: 'Level 1' },
  { id: 'zone-a', type: 'ZONE', name: 'Zone A' },
  { id: 'plain-unit', name: 'East Wing' },
];
const slots = [
  { id: 'slot-1', code: 'CarParkingSpace_001', unitId: 'zone-a' },
  { id: 'slot-orphan', code: 'CarParkingSpace_002', unitId: 'missing-unit' },
];

test('SPARK-399: formatMaintenanceScope formats valid SITE, UNIT, and SLOT windows using explicit scope', () => {
  assert.equal(
    rules.formatMaintenanceScope({ scope: 'SITE', unitId: null, slotId: null }, units, slots),
    'Whole site',
  );
  assert.equal(
    rules.formatMaintenanceScope({ scope: 'UNIT', unitId: 'floor-1', slotId: null }, units, slots),
    'FLOOR: Level 1',
  );
  assert.equal(
    rules.formatMaintenanceScope({ scope: 'UNIT', unitId: 'plain-unit', slotId: null }, units, slots),
    'East Wing',
  );
  assert.equal(
    rules.formatMaintenanceScope({ scope: 'UNIT', unitId: '12345678-aaaa-bbbb-cccc-000000000001', slotId: null }, units, slots),
    'Unit 12345678',
  );
  assert.equal(
    rules.formatMaintenanceScope({ scope: 'SLOT', unitId: 'zone-a', slotId: 'slot-1' }, units, slots, layout.formatSlotLabel),
    'CAR-001 (Zone A)',
  );
  assert.equal(
    rules.formatMaintenanceScope({ scope: 'SLOT', unitId: null, slotId: 'slot-1' }, units, slots, layout.formatSlotLabel),
    'CAR-001 (Zone A)',
  );
  assert.equal(
    rules.formatMaintenanceScope({ scope: 'SLOT', unitId: null, slotId: 'slot-orphan' }, units, slots, layout.formatSlotLabel),
    'CAR-002',
  );
  assert.equal(
    rules.formatMaintenanceScope({ scope: 'SLOT', unitId: 'zone-a', slotId: 'abcdef12-0000-0000-0000-000000000009' }, units, slots, layout.formatSlotLabel),
    'abcdef12 (Zone A)',
  );
});

test('SPARK-399: missing, blank, or unknown scope never falls back to Whole site', () => {
  for (const candidate of [
    { unitId: null, slotId: null },
    { scope: null, unitId: null, slotId: null },
    { scope: undefined, unitId: null, slotId: null },
    { scope: '', unitId: null, slotId: null },
    { scope: 'site', unitId: null, slotId: null },
    { scope: 'BLOCK', unitId: 'zone-a', slotId: null },
    { scope: null, unitId: 'zone-a', slotId: null },
    { scope: undefined, unitId: 'zone-a', slotId: 'slot-1' },
  ]) {
    const label = rules.formatMaintenanceScope(candidate, units, slots, layout.formatSlotLabel);
    assert.equal(label, 'Scope unavailable', `Expected Scope unavailable for ${JSON.stringify(candidate)}`);
    assert.notEqual(label, 'Whole site');
  }
});

test('SPARK-399: contradictory scope/id combinations return Scope unavailable', () => {
  const zeroGuid = '00000000-0000-0000-0000-000000000000';
  for (const candidate of [
    { scope: 'SITE', unitId: 'zone-a', slotId: null },
    { scope: 'SITE', unitId: null, slotId: 'slot-1' },
    { scope: 'SITE', unitId: 'zone-a', slotId: 'slot-1' },
    { scope: 'UNIT', unitId: null, slotId: null },
    { scope: 'UNIT', unitId: '', slotId: null },
    { scope: 'UNIT', unitId: 'zone-a', slotId: 'slot-1' },
    { scope: 'SLOT', unitId: 'zone-a', slotId: null },
    { scope: 'SLOT', unitId: null, slotId: '' },
    { scope: 'SLOT', unitId: zeroGuid, slotId: 'slot-1' },
    { scope: 'SLOT', unitId: 'zone-a', slotId: zeroGuid },
    { scope: 'UNIT', unitId: zeroGuid, slotId: null },
  ]) {
    assert.equal(
      rules.formatMaintenanceScope(candidate, units, slots, layout.formatSlotLabel),
      'Scope unavailable',
      `Expected Scope unavailable for contradictory ${JSON.stringify(candidate)}`,
    );
  }
});

test('SPARK-406: ServiceAvailabilityPanel retires boundary setTimeout/polling and structureRules removes nextMaintenanceBoundaryMs', () => {
  assert.equal(rules.nextMaintenanceBoundaryMs, undefined);

  const panelSource = fs.readFileSync(
    path.join(__dirname, '../../FE/src/roles/owner/structure/ServiceAvailabilityPanel.tsx'),
    'utf8',
  );
  assert.equal(panelSource.includes('nextMaintenanceBoundaryMs'), false);
  assert.equal(panelSource.includes('setTimeout'), false);
  assert.equal(panelSource.includes('setInterval'), false);
  assert.match(panelSource, /onClick=\{onChanged\}[\s\S]*Refresh status/);
});
