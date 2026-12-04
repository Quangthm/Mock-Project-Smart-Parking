const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');
const ts = require('../../FE/node_modules/typescript');

const demoSiteId = 'b0000000-0000-4000-8000-000000000001';

function load(file, imports, globals = {}) {
  const source = fs.readFileSync(path.join(__dirname, '../../FE/src', file), 'utf8')
    .replace(/import\.meta\.env\.\w+/g, 'undefined');
  const js = ts.transpileModule(source, {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, jsx: ts.JsxEmit.ReactJSX },
  }).outputText;
  const context = {
    exports: {},
    Error,
    require: name => {
      if (!(name in imports)) throw new Error(`Unexpected import: ${name}`);
      return imports[name];
    },
    ...globals,
  };
  vm.runInNewContext(js, context);
  return context.exports;
}

test('monthly pass toast requires Operations activation and deduplicates repeated results and reloads', () => {
  const items = new Map();
  const calls = [];
  const globals = { sessionStorage: { getItem: key => items.get(key) ?? null, setItem: (key, value) => items.set(key, value) } };
  const imports = {
    './authApi': { getSessionGeneration: () => 3 },
    './uiToast': { showUiToast: (...args) => calls.push(args) },
  };
  const { announceMonthlyPassActivation } = load('lib/monthlyPassConfirmation.ts', imports, globals);
  const status = { requestId: 'request-1', expireAt: '2027-01-01T00:00:00Z' };
  announceMonthlyPassActivation({ ...status, state: 'PENDING_PAYMENT' }, 'Vincom');
  announceMonthlyPassActivation({ ...status, state: 'REFUND_REQUESTED' }, 'Vincom');
  assert.equal(calls.length, 0);

  const active = { ...status, state: 'ACTIVE' };
  announceMonthlyPassActivation(active, 'Vincom');
  announceMonthlyPassActivation(active, 'Vincom');
  load('lib/monthlyPassConfirmation.ts', imports, globals).announceMonthlyPassActivation(active, 'Vincom');
  assert.equal(calls.length, 1);
  assert.equal(calls[0][0], 'Monthly parking pass activated');
  assert.match(calls[0][1], /Vincom.*Valid until/);
  assert.deepEqual(calls[0].slice(2), ['success', 3]);
});

test('payOS return preference is scoped to the account and order', () => {
  const items = new Map();
  const api = load('lib/monthlyPassConfirmation.ts', {
    './authApi': {}, './uiToast': {},
  }, { sessionStorage: { getItem: key => items.get(key) ?? null, setItem: (key, value) => items.set(key, value) } });
  const reference = { requestId: 'monthly-pass', siteName: 'Vincom' };
  api.rememberMonthlyPassReturn('driver-a', 'order-a', reference);
  assert.equal(api.readMonthlyPassReturn('driver-a', 'ORDER-A').requestId, reference.requestId);
  assert.equal(api.readMonthlyPassReturn('driver-b', 'order-a'), null);
  assert.equal(api.readMonthlyPassReturn('driver-a', 'order-b'), null);
});

test('monthly pass return waits for the active pass and rejects a mismatched payment order', async () => {
  for (const matchingOrder of [true, false]) {
    const reads = [];
    const announcements = [];
    const timers = [];
    let runEffect;
    const jsx = (type, props) => ({ type, props });
    const imports = {
      react: {
        useState: initial => [initial, () => {}],
        useEffect: effect => { runEffect = effect; },
      },
      'react/jsx-runtime': { jsx, jsxs: jsx },
      'react-router-dom': { useNavigate: () => () => {} },
      '../../../components/brand/BrandLogo': {},
      '../../../context/AppContext': { useApp: () => ({}) },
      '../../../lib/authApi': { getSessionGeneration: () => 3 },
      '../../../lib/monthlyPassConfirmation': {
        announceMonthlyPassActivation: (...args) => announcements.push(args),
        isMonthlyPassPending: state => state === 'PENDING_PAYMENT',
      },
      '../../../lib/passSubscriptionsApi': { passSubscriptionsApi: { status: async id => {
        reads.push(id);
        return { requestId: id, paymentOrderId: matchingOrder ? 'order-a' : 'order-b',
          state: matchingOrder && reads.length === 1 ? 'PENDING_PAYMENT' : 'ACTIVE' };
      } } },
      '../subcriptions/MonthlyPassProgress': {},
    };
    const { MonthlyPassCheckoutReturn } = load('roles/driver/payments/MonthlyPassCheckoutReturn.tsx', imports, {
      window: { setTimeout: callback => timers.push(callback), clearTimeout() {} },
    });
    MonthlyPassCheckoutReturn({ orderId: 'order-a', reference: { requestId: 'pass', siteName: 'Vincom' } });
    const stop = runEffect();
    await new Promise(resolve => setImmediate(resolve));
    assert.deepEqual(reads, ['pass']);
    assert.equal(announcements.length, 0);

    if (matchingOrder) {
      await timers.shift()();
      assert.equal(announcements.length, 1);
      assert.equal(announcements[0][0].state, 'ACTIVE');
    }
    assert.equal(timers.length, 0);
    stop();
  }
});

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
