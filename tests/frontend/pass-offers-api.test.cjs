const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');
const ts = require('../../FE/node_modules/typescript');

const demoSiteId = 'b0000000-0000-4000-8000-000000000001';

function load(file, imports) {
  const source = fs.readFileSync(path.join(__dirname, '../../FE/src', file), 'utf8')
    .replace(/import\.meta\.env\.\w+/g, 'undefined');
  const js = ts.transpileModule(source, {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
  }).outputText;
  const context = {
    exports: {},
    Error,
    require: name => {
      if (!(name in imports)) throw new Error(`Unexpected import: ${name}`);
      return imports[name];
    },
  };
  vm.runInNewContext(js, context);
  return context.exports;
}

test('pass offers translate the demo lot slug to the seeded backend site UUID', async () => {
  const requests = [];
  const api = load('lib/passPlansApi.ts', {
    './authApi': {
      request: async (...args) => {
        requests.push(args);
        return { success: true, data: { offers: [], yearlyBlockedByQ05: true } };
      },
    },
  });

  await api.passPlansApi.offers('lot-001');

  assert.equal(requests[0][0], `/sites/${demoSiteId}/pass-offers`);
});

test('pass offers preserve authoritative UUIDs from backend discovery', async () => {
  const requests = [];
  const api = load('lib/passPlansApi.ts', {
    './authApi': {
      request: async (...args) => {
        requests.push(args);
        return { success: true, data: { offers: [], yearlyBlockedByQ05: true } };
      },
    },
  });

  await api.passPlansApi.offers(demoSiteId);

  assert.equal(requests[0][0], `/sites/${demoSiteId}/pass-offers`);
});

test('pass purchase preparation uses the same resolved site UUID as offer lookup', async () => {
  const requests = [];
  const plansApi = load('lib/passPlansApi.ts', {
    './authApi': { request: async () => { throw new Error('not used'); } },
  });
  const api = load('lib/passSubscriptionsApi.ts', {
    './authApi': {
      request: async (...args) => {
        requests.push(args);
        return { success: true, data: { requestId: 'request-1', state: 'PENDING_AUTHORIZATION' } };
      },
    },
    './passPlansApi': { resolvePassServiceSiteId: plansApi.resolvePassServiceSiteId },
    './vehiclesApi': { canonicalVietnamesePlate: plate => plate.trim().toUpperCase().replace(/[\s.-]/g, '') },
  });
  const offer = {
    planId: 'f1000000-0000-4000-8000-000000000001',
    planRevision: 1,
    financialTermId: 'f2000000-0000-4000-8000-000000000001',
    financialTermRevision: 1,
    productType: 'MONTHLY',
    vehicleType: 'CAR',
    fullPeriodPrice: 500000,
    currency: 'VND',
    zoneId: null,
    ordinaryCoverageRules: { dayCovered: true, nightCovered: true, excludedZoneIds: [] },
  };

  await api.passSubscriptionsApi.prepare('lot-001', 'vehicle-1', offer, 'key-1');

  assert.equal(requests[0][0], '/pass-subscriptions');
  assert.equal(requests[0][2].siteId, demoSiteId);
});

test('My Passes loads account-owned Operations subscriptions', async () => {
  const requests = [];
  const subscriptions = [{
    requestId: 'request-1',
    state: 'ACTIVE',
    siteId: demoSiteId,
    vehicleId: 'vehicle-1',
    licensePlate: '51A12345',
    vehicleType: 'CAR',
    planId: 'plan-1',
    productType: 'MONTHLY',
    amount: 500000,
    currency: 'VND',
    activeAt: '2026-12-01T08:00:00Z',
    expireAt: '2027-01-01T08:00:00Z',
    paymentExpiresAt: null,
  }];
  const api = load('lib/passSubscriptionsApi.ts', {
    './authApi': {
      request: async (...args) => {
        requests.push(args);
        return { success: true, data: subscriptions };
      },
    },
    './passPlansApi': { resolvePassServiceSiteId: id => id },
    './vehiclesApi': { canonicalVietnamesePlate: plate => plate.trim().toUpperCase().replace(/[\s.-]/g, '') },
  });

  const result = await api.passSubscriptionsApi.mine();

  assert.equal(requests[0][0], '/pass-subscriptions');
  assert.equal(requests[0][1], 'GET');
  assert.equal(result[0].requestId, 'request-1');
});

test('continuing a pending pass reads its existing request status', async () => {
  const requests = [];
  const api = load('lib/passSubscriptionsApi.ts', {
    './authApi': {
      request: async (...args) => {
        requests.push(args);
        return { success: true, data: { requestId: 'request/1', state: 'PENDING_PAYMENT', paymentOrderId: 'order-1' } };
      },
    },
    './passPlansApi': { resolvePassServiceSiteId: id => id },
    './vehiclesApi': { canonicalVietnamesePlate: plate => plate },
  });

  const result = await api.passSubscriptionsApi.status('request/1');

  assert.equal(requests.length, 1);
  assert.equal(requests[0][0], '/pass-subscriptions/request%2F1');
  assert.equal(requests[0][1], 'GET');
  assert.equal(result.paymentOrderId, 'order-1');
});

test('duplicate-pass UI guard blocks current same-site plate coverage only', () => {
  const api = load('lib/passSubscriptionsApi.ts', {
    './authApi': { request: async () => { throw new Error('not used'); } },
    './passPlansApi': { resolvePassServiceSiteId: id => id },
    './vehiclesApi': { canonicalVietnamesePlate: plate => plate.trim().toUpperCase().replace(/[\s.-]/g, '') },
  });
  const now = Date.parse('2026-12-10T00:00:00Z');
  const pass = {
    siteId: demoSiteId,
    licensePlate: '51A-123.45',
    state: 'ACTIVE',
    activeAt: '2026-12-01T00:00:00Z',
    expireAt: '2027-01-01T00:00:00Z',
  };

  assert.equal(api.findBlockingPassSubscription([pass], demoSiteId, '51A12345', now), pass);
  assert.equal(api.findBlockingPassSubscription([pass], 'another-site', '51A12345', now), undefined);
  assert.equal(api.findBlockingPassSubscription([{ ...pass, expireAt: '2026-12-01T00:00:00Z' }], demoSiteId, '51A12345', now), undefined);
  assert.equal(api.findBlockingPassSubscription([{ ...pass, expireAt: null }], demoSiteId, '51A12345', now).expireAt, null);
  assert.equal(api.findBlockingPassSubscription([{ ...pass, state: 'PENDING_PAYMENT' }], demoSiteId, '51A12345', now).state, 'PENDING_PAYMENT');
});
