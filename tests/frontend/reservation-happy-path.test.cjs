const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const test = require('node:test');
const ts = require('../../FE/node_modules/typescript');

function load(file, mocks, globals = {}) {
  const source = fs.readFileSync(path.join(__dirname, '../../FE/src', file), 'utf8')
    .replace('import.meta.env.VITE_RESERVATION_API_BASE_URL', JSON.stringify('/operations'));
  const js = ts.transpileModule(source, { compilerOptions: {
    module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2020, jsx: ts.JsxEmit.ReactJSX,
  } }).outputText;
  const context = { exports: {}, require: name => {
    assert.ok(name in mocks, `Unexpected dependency: ${name}`);
    return mocks[name];
  }, ...globals };
  vm.runInNewContext(js, context);
  return context.exports;
}
const selection = { vehicleId: 'vehicle', siteId: 'site', requestedSlotId: '917820fe-d339-4007-aa5f-2d5180e53fd4', start: '2026-12-01T03:00:00.000Z', end: '2026-12-01T05:00:00.000Z', paymentMethod: 'PAYOS' };
const quoteSelection = { licensePlate: '51A12345', requestedSlotId: selection.requestedSlotId, start: selection.start, end: selection.end, paymentMethod: 'PAYOS' };
const quoteIntent = { ...quoteSelection, quoteId: '90411434-635c-4526-b579-434d826ed2f8' };
const quote = { ...quoteIntent, canonicalPlate: quoteSelection.licensePlate, siteId: selection.siteId,
  validUntil: '2099-01-01T00:00:00Z', isCovered: false, bookedAmount: 40000, coveredAmount: 0, depositAmount: 20000, currency: 'VND',
  disclosure: 'Reviewed quote', operationalPolicy: { values: {} } };

test('reservation adapter sends the reviewed intent and stable idempotency key to Operations', async () => {
  const calls = [];
  const { reservationsApi: api } = load('lib/reservationsApi.ts', { './authApi': { request: async (...args) => { calls.push(args); return { success: true, data: {} }; } } });
  await api.preview(selection);
  await api.reviewQuote(quoteSelection);
  await api.submitQuote(quoteIntent, 'quote-key');
  await api.submitQuote(quoteIntent, 'quote-key');
  assert.equal(calls[0][0], '/reservation-price-previews');
  assert.deepEqual(calls[1].slice(0, 3), ['/reservation-quotes', 'POST', quoteSelection]);
  assert.deepEqual(calls[2].slice(0, 5), ['/reservation-requests', 'POST', quoteIntent, '/api', '/operations']);
  assert.equal(calls[2][5]['Idempotency-Key'], 'quote-key');
  assert.deepEqual(calls[3], calls[2]);
  assert.equal(api.review, undefined);
  assert.equal(api.submit, undefined);
  await api.receipt('receipt'); await api.booking('booking'); await api.list(); await api.requestForOrder('order');
  assert.deepEqual(calls.slice(4).map(call => call[0]), ['/reservation-requests/receipt', '/me/reservations/booking', '/me/reservations?pageSize=100', '/me/reservations/by-order/order/request']);
});

test('reservation adapter propagates failed requests without fabricating a booking', async () => {
  const { reservationsApi: api } = load('lib/reservationsApi.ts', { './authApi': { request: async () => ({ success: false }) } });
  await assert.rejects(api.submitQuote(quoteIntent, 'key'), /no result/);
});

test('booking shows a newly registered car and preserves it when a pending list returns older data', async () => {
  const vehicle = {id:'new-car', rawPlate:'51A-123.45', canonicalPlate:'51A12345', vehicleType:'CAR'};
  const lot = {id:'site', name:'Test site', slots:[], type:'outdoor'};
  let resolveList, reads = 0, generation = 1;
  const vehicleModule = load('lib/vehiclesApi.ts', {
    './authApi': {getSessionGeneration: () => generation, request: async (resource, method) => {
      if (method === 'POST') return {success:true,data:vehicle};
      if (resource === '/registration-claims') return {success:true,data:[]};
      reads++;
      return new Promise(resolve => { resolveList = resolve; });
    }},
  });
  let slot = 0, mounted = false;
  const state = [], effects = [];
  const jsx = (type, props) => ({type, props});
  const component = load('roles/driver/booking/BookingFlow.tsx', {
    react: {
      useState(initial) {
        const i = slot++;
        if (!(i in state)) state[i] = i === 0 ? 'details' : typeof initial === 'function' ? initial() : initial;
        return [state[i], value => { state[i] = typeof value === 'function' ? value(state[i]) : value; }];
      },
      useEffect(effect) { if (!mounted) effects.push(effect); },
      useMemo(make) { return make(); },
    },
    'react/jsx-runtime': {jsx, jsxs:jsx},
    '../../../context/AppContext': {useApp:() => ({ user:{id:'driver'} })},
    '../../../lib/authApi': {getSessionGeneration:() => generation},
    '../../../lib/vehiclesApi': vehicleModule,
    '../data/data': {driverData:{getLots:() => [lot]}},
    '../data/paymentOptions': {},
    '../../../lib/driverReservationApi': {},
    './ReservationCheckout': {}, './reservation-checkout.css': {},
    './bookingEntry': load('roles/driver/booking/bookingEntry.ts', {
      '../../../lib/parkingApi': {}, '../../../lib/driverSlotMapping': {},
    }),
    './BookingDateTimePicker': {},
    '../../../components/ui/RoundedSelect': {RoundedSelect:'select'},
    '../../../components/VehicleImageInput': {}, '../../../components/ui/PageHeader': {},
    '../../../components/3d/Parking3DViewer': {}, '../../../components/feedback/ErrorBoundary': {},
    '../../../components/icon/UntitledIcon': {}, '../../../components/modals/LotPolicyModal': {},
  }, {window:{addEventListener() {}, removeEventListener() {}}}).BookingFlow;
  const props = {lot, onDone() {}};
  const render = () => { slot = 0; return JSON.stringify(component(props).type(props)); };
  render();
  mounted = true;
  effects.forEach(effect => effect());
  const input = {plate:vehicle.rawPlate, vehicleType:'CAR', imageAssetId:'asset'};
  await vehicleModule.vehiclesApi.save(input);
  assert.match(render(), /51A-123\.45/);
  resolveList({success:true,data:[]});
  await new Promise(resolve => setImmediate(resolve));
  assert.match(render(), /51A-123\.45/);
  assert.equal(reads, 1);
  let events = 0;
  vehicleModule.subscribeVehicleRegistration(() => { events++; });
  generation++;
  await vehicleModule.vehiclesApi.save(input);
  assert.equal(events, 0, 'a new login must not update subscribers from the old login');
});

// A small hook harness exercises client transitions with mocked services; it is not browser/E2E evidence.
const requestKey = '0854e9bf-b070-47b9-ab2f-b8b294186acf';
const receiptId = '22680f58-0737-46fa-9a53-6d5201bf7bdd';

function checkout(api = {}, storage = new Map()) {
  const hooks = []; let index = 0; let snapshot = null; let financial = null; let generation = 1; let subscribed;
  const jsx = (type, props) => ({ type, props });
  const component = load('roles/driver/booking/ReservationCheckout.tsx', {
    react: {
      useState: initial => { const i = index++; if (!(i in hooks)) hooks[i] = typeof initial === 'function' ? initial() : initial; return [hooks[i], value => { hooks[i] = typeof value === 'function' ? value(hooks[i]) : value; }]; },
      useRef: initial => { const i = index++; return hooks[i] ?? (hooks[i] = { current: initial }); },
      useEffect: (effect, deps) => {
        const i = index++;
        if (!hooks[i] || deps.some((v,j) => hooks[i][j] !== v)) { hooks[i] = deps; effect(); }
      },
    },
    'react/jsx-runtime': { jsx, jsxs: jsx, Fragment: 'fragment' },
    '../../../lib/authApi': { getSessionGeneration: () => generation },
    '../../../lib/reservationsApi': { reservationsApi: { reviewQuote: api.review ?? (async () => quote), submitQuote: api.submit, booking: api.booking } },
    '../../../lib/reservationConfirmationToast': { announceReservationConfirmation() {} },
    '../../../lib/reservationProgress': { useReservationProgress: id => { subscribed = id; return { snapshot, checkout: financial, connected: true }; } },
    '../../../lib/formatStatus': { formatStatus: value => value },
    '../../../components/icon/UntitledIcon': { UntitledIcon: 'UntitledIcon' },
    '../payments/PaymentCheckout': { PaymentCheckout: 'PaymentCheckout' },
  }, {
    sessionStorage: { getItem: key => storage.get(key) ?? null, setItem: (key, value) => storage.set(key, value), removeItem: key => storage.delete(key) },
    crypto: { randomUUID: () => requestKey },
    window: { dispatchEvent() {}, setInterval() {} }, Event: class {},
  }).ReservationCheckout;
  let tree;
  function render() { index = 0; tree = component({ selection: quoteSelection, selectedSlotLabel: 'A-12', storageKey: 'driver-account', onDone() {} }); return tree; }
  function walk(node) {
    if (Array.isArray(node)) return node.flatMap(walk);
    if (!node || typeof node !== 'object') return [];
    return [node, ...walk(node.props?.children)];
  }
  function nodes() { return walk(tree); }
  function button(label) { return nodes().find(node => node.type === 'button' && node.props.children === label); }
  async function settle() { await new Promise(resolve => setImmediate(resolve)); render(); }
  async function click(label) { button(label).props.onClick(); render(); await settle(); }
  async function accept() { await settle(); nodes().find(node => node.type === 'input').props.onChange({ target: { checked: true } }); render(); await click('Accept terms and reserve'); }
  render();
  return { render, nodes, button, click, accept, settle, storage, payment: value => { financial = value; render(); }, requestId: () => subscribed, progress: value => { snapshot = value; render(); }, switchAccount: () => { generation++; } };
}

test('opening checkout loads one quote and leaves reservation consent unchecked', async () => {
  let reads = 0;
  const f = checkout({
    review: async payload => { assert.equal(payload, quoteSelection); reads++; return quote; },
    submit: () => assert.fail('loading a quote must not submit a reservation'),
  });
  await f.settle();
  f.render();
  assert.equal(reads, 1);
  assert.equal(f.button('Review price and terms'), undefined);
  assert.equal(f.button('Accept terms and reserve').props.disabled, true);
  assert.equal(f.nodes().find(node => node.type === 'input').props.checked, false);
});

test('quote failure waits for explicit retry', async () => {
  let reads = 0;
  const f = checkout({ review: async () => {
    if (++reads === 1) throw new Error('Quote service unavailable');
    return quote;
  } });
  await f.settle();
  assert.equal(reads, 1);
  assert.equal(f.button('Accept terms and reserve'), undefined);
  await f.click('Retry loading price and terms');
  assert.equal(reads, 2);
  assert.equal(f.button('Accept terms and reserve').props.disabled, true);
});

test('happy path waits for a real order and never treats HOLD_CREATED as CONFIRMED', async () => {
  let booking = { requestId: 'request', admissionState: 'HOLD_CREATED', checks: {account:'SUCCEEDED',vehicle:'SUCCEEDED',facility:'SUCCEEDED',booking:'SUCCEEDED'}, reservationId: 'booking', reservationState: 'PENDING_PAYMENT', orderId: null, holdExpiresAt: '2099-01-01T00:00:00Z', bookedAmount: 40000, depositAmount: 20000 };
  const receipt = { requestId: 'request', state: 'HOLD_CREATED', reservationId: 'booking' };
  const f = checkout({ submit: async () => receipt });
  await f.accept(); f.progress(booking);
  assert.equal(f.nodes().some(node => node.type === 'PaymentCheckout'), false);
  assert.equal(f.button('Done'), undefined);
  f.payment({ state: 'PAYABLE', orderId: 'payment-order', holdExpiresAt:booking.holdExpiresAt });
  f.progress(booking);
  assert.equal(f.nodes().find(node => node.type === 'PaymentCheckout').props.reservationOrderId, 'payment-order');
  assert.equal(f.button('Done'), undefined);
  f.payment({ state: 'PAID', orderId: 'payment-order' });
  assert.equal(f.nodes().find(node => node.type === 'PaymentCheckout').props.paymentConfirmed, true);
  assert.equal(f.button('Done'), undefined);
  f.progress({ ...booking, reservationState: 'CONFIRMED' });
  assert.ok(f.button('Done'));
});

test('pass review and zero confirmation show the reserved space and linkage without payable checkout', async () => {
  const reservationId = 'confirmed-booking';
  const booking = {requestId: receiptId, admissionState: 'CONFIRMED', reservationId, reservationState: 'CONFIRMED',
    orderId: null, holdExpiresAt: null, bookedAmount: 40000, depositAmount: 0, currency: 'VND',
    checks: {account:'SUCCEEDED', vehicle:'SUCCEEDED', facility:'SUCCEEDED', booking:'SUCCEEDED'}};
  const f = checkout({
    review: async () => ({...quote, isCovered: true, coveredAmount: 40000, depositAmount: 0}),
    submit: async intent => {
      assert.equal(intent.quoteId, quote.quoteId);
      return {requestId: receiptId, state: 'CHECKING'};
    },
    booking: async id => ({reservationId: id, requestedSlotId: selection.requestedSlotId, zeroReceiptId: null}),
  });
  await f.settle();
  assert.ok(f.nodes().find(node => node.type === 'dt' && node.props.children === 'Parking pass deduction'));
  assert.ok(f.nodes().find(node => node.type === 'dd' && node.props.children === '0 VND'));
  await f.accept();
  f.progress(booking);
  await f.settle();
  assert.ok(f.button('Done'));
  assert.match(JSON.stringify(f.nodes()), /Confirmed space.*A-12/);
  assert.match(JSON.stringify(f.nodes()), /when it is linked/);
  f.payment({state: 'PAID', orderId: 'zero-order'});
  f.progress({...booking, orderId: 'zero-order'});
  await f.settle();
  assert.match(JSON.stringify(f.nodes()), /receipt is linked/);
  assert.equal(f.nodes().some(node => node.type === 'PaymentCheckout'), false);
  assert.doesNotMatch(JSON.stringify(f.nodes()), /Payment deadline|Deposit paid|Payment received/);
});

test('ambiguous submission survives remount and retries exactly the same intent/key', async () => {
  let sent;
  const f = checkout({ submit: async (...args) => { sent = JSON.parse(JSON.stringify(args)); throw new Error('Network unavailable'); } });
  await f.accept();
  assert.deepEqual(sent, [quoteIntent, requestKey]);
  const resumed = checkout({ submit: async (...args) => { assert.deepEqual(JSON.parse(JSON.stringify(args)), sent); return { requestId: receiptId, state: 'CHECKING' }; } }, f.storage);
  assert.ok(resumed.button('Retry same request'));
  await resumed.click('Retry same request');
  assert.equal(resumed.button('Retry same request'), undefined);
});

test('saved terms and malformed intents cannot resubmit, but a known request can recover', () => {
  const legacy = { key: requestKey, intent: { ...selection, termsId: 'terms', termsVersion: 'v1' } };
  const submit = () => assert.fail('opening storage must not create a reservation');
  for (const attempt of [legacy, { ...legacy, intent: { ...quoteIntent, quoteId: null } },
    { ...legacy, intent: quoteIntent, key: 'bad-key' }, { ...legacy, intent: quoteIntent, requestId: 'bad-id' }]) {
    const f = checkout({ submit }, new Map([['driver-account', JSON.stringify(attempt)]]));
    assert.equal(f.requestId(), undefined);
    assert.equal(f.button('Retry same request'), undefined);
    assert.ok(f.nodes().some(node => node.props?.role === 'status'));
  }
  const f = checkout({ submit }, new Map([['driver-account', JSON.stringify({ ...legacy, requestId: receiptId })]]));
  assert.equal(f.requestId(), receiptId);
  assert.equal(f.button('Retry same request'), undefined);
  assert.equal(f.nodes().some(node => node.type === 'PaymentCheckout'), false);
  assert.equal(f.button('Done'), undefined);
});

test('late admission responses after account switch do not persist foreign receipts', async () => {
  let resolve;
  const f = checkout({ submit: () => new Promise(done => { resolve = done; }) });
  await f.accept();
  f.switchAccount();
  resolve({ requestId: 'foreign-response', state: 'HOLD_CREATED', reservationId: 'foreign-booking' });
  await new Promise(done => setImmediate(done));
  assert.equal(JSON.parse([...f.storage.values()][0]).requestId, undefined);
});

test('SignalR joins before one recovery read, merges by request revision and fences a changed login', async () => {
  let generation = 4, tokenProvider, handler, hint, reconnect, disconnect, finishRead;
  const pending = [], checkoutStates = [];
  const calls = [], versions = [], availability = [];
  const connection = {
    on(name, callback) { if (name === 'ReservationProgress') handler = callback; else if (name === 'ReservationCheckoutChanged') hint = callback; },
    off() {}, onreconnecting(callback) { disconnect = callback; }, onreconnected(callback) { reconnect = callback; }, onclose() {},
    async start() { calls.push('start'); }, async invoke(method, id) { calls.push([method,id]); },
    async stop() { calls.push('stop'); },
  };
  class Builder {
    withUrl(url, options) { assert.equal(url, '/operations/hubs/reservation-progress'); tokenProvider = options.accessTokenFactory; return this; }
    withAutomaticReconnect() { return this; }
    configureLogging() { return this; }
    build() { return connection; }
  }
  const fixture = load('lib/reservationProgress.ts', {
    react: {}, '@microsoft/signalr': {HubConnectionBuilder: Builder, HttpTransportType: {WebSockets: 1, ServerSentEvents: 2}, LogLevel: {None: 6}},
    './paymentApi': {paymentApi:{reservationCheckout: () => new Promise(resolve => pending.push(resolve))}},
    './authApi': {getSessionGeneration: () => generation, ensureAccessToken: async () => 'driver-token'},
    './reservationsApi': {reservationServer: '/operations', reservationsApi: { progress: id => {
      calls.push(['read', id]); return new Promise(resolve => { finishRead = resolve; });
    }}},
  });
  const snapshot = (version, requestId = 'ours') => ({requestId, version, checks: {}, eventId: 'event-' + version});
  const flush = () => new Promise(resolve => setImmediate(resolve));
  const stop = fixture.watchReservationProgress('ours', s => versions.push(s.version), v => availability.push(v), v => checkoutStates.push(v?.state ?? v));
  await flush();
  assert.equal(await tokenProvider(), 'driver-token');
  assert.deepEqual(calls, ['start',['Subscribe','ours'],['read','ours']]);
  handler(snapshot(4)); handler(snapshot(4)); handler(snapshot(9,'foreign')); finishRead(snapshot(2)); await flush();
  assert.deepEqual(versions, [4]); assert.deepEqual(availability, [true]);
  assert.equal(pending.length, 1);
  hint('foreign');
  assert.equal(pending.length, 1);
  hint('ours');
  pending[1]({state:'PAYABLE', reservationId:'ours'});
  pending[0]({state:'MISSING', reservationId:null});
  await flush();
  assert.deepEqual(checkoutStates, ['PAYABLE']);
  disconnect();
  const recovering = reconnect();
  await flush();
  assert.deepEqual(calls.slice(3), [['Subscribe','ours'],['read','ours']]);
  assert.equal(pending.length, 3);
  pending[2]({state:'PAID', reservationId:'ours'});
  finishRead(snapshot(6)); await recovering;
  assert.deepEqual(checkoutStates, ['PAYABLE',null,'PAID']);
  handler(snapshot(5));
  assert.deepEqual(versions, [4,6]); assert.deepEqual(availability, [true,false,true]);
  generation++;
  handler(snapshot(7)); await assert.rejects(tokenProvider, /sign-in changed/);
  stop(); handler(snapshot(8));
  assert.deepEqual(versions, [4,6]); assert.equal(calls.at(-1), 'stop');
});

test('financial SignalR success binds once to the scoped order and survives a stale checkout response', async () => {
  const handlers = new Map(), reads = [], states = [];
  let generation = 1;
  const request = 'a0e97ab1-6222-4cd4-a6f7-cf960334344f';
  const order = 'f7e1ff6b-c768-48c6-9c78-64d381aba8ba';
  const foreign = '8b6c372a-bacb-41bf-b6d1-b911c8284b27';
  const notice = {
    eventId: 'c0aa19d0-95d8-4dfb-a6d9-0869d9559c10', reservationId: request, paymentOrderId: order,
    paymentTransactionId: '77b70a74-af4e-49fc-bca0-2bd38757b196',
    amount: 30000, currency: 'VND', outcome: 'SUCCEEDED', occurredAt: '2026-11-26T08:54:41Z',
  };
  const connection = {
    on: (name, callback) => handlers.set(name, callback), off() {}, onreconnecting() {}, onreconnected() {},
    onclose() {}, async start() {}, async invoke() {}, async stop() {},
  };
  class Builder {
    withUrl() { return this; }
    withAutomaticReconnect() { return this; }
    configureLogging() { return this; }
    build() { return connection; }
  }
  const fixture = load('lib/reservationProgress.ts', {
    react: {}, '@microsoft/signalr': {HubConnectionBuilder: Builder, HttpTransportType: {WebSockets: 1, ServerSentEvents: 2}, LogLevel: {None: 6}},
    './paymentApi': {isPaymentOrderId: value => typeof value === 'string' && value.length === 36,
      paymentApi: {reservationCheckout: () => new Promise(resolve => reads.push(resolve))}},
    './authApi': {getSessionGeneration: () => generation, ensureAccessToken: async () => 'token'},
    './reservationsApi': {reservationServer: '/operations', reservationsApi: {
      progress: async () => ({requestId: request, version: 1, reservationState: 'PENDING_PAYMENT', checks: {}}),
    }},
  });
  const flush = () => new Promise(resolve => setImmediate(resolve));
  const progress = [];
  const stop = fixture.watchReservationProgress(request, value => progress.push(value.reservationState), () => {},
    value => states.push(value?.state));
  await flush();
  const receive = handlers.get('ReservationPaymentSucceeded');
  const payable = {state: 'PAYABLE', reservationId: request, orderId: order};
  receive({...notice, reservationId: foreign});
  receive(notice);
  assert.deepEqual(states, []);
  reads[0](payable);
  await flush();
  assert.deepEqual(states, ['PAID']);
  handlers.get('ReservationCheckoutChanged')(request);
  receive({...notice, paymentOrderId: foreign});
  receive(notice);
  reads[1](payable);
  await flush();
  assert.deepEqual(states, ['PAID']);
  assert.deepEqual(progress, ['PENDING_PAYMENT']);
  assert.equal(reads.length, 2);
  generation++;
  receive(notice);
  stop();
  assert.deepEqual(states, ['PAID']);
});

test('payment return schedules status checks only for standalone orders', async () => {
  const order = 'f7e1ff6b-c768-48c6-9c78-64d381aba8ba';
  const requestId = 'a0e97ab1-6222-4cd4-a6f7-cf960334344f';
  const historicalReservationId = '22222222-2222-4222-8222-222222222222';
  const wrongOrder = '33333333-3333-4333-8333-333333333333';
  for (const route of ['reservation', 'legacy-reservation', 'legacy-failed', 'foreign-order', 'foreign-account',
    'closed-fence', 'standalone', 'legacy-standalone', 'lookup-unavailable']) {
    let index = 0, changed = false, reads = 0, timers = 0, lookups = 0, operationsReads = 0, subscribed;
    const historical = ['legacy-reservation', 'legacy-failed', 'foreign-order', 'foreign-account'].includes(route);
    let snapshot = null, tree;
    const slots = [], effects = [];
    const react = {
      useState(initial) {
        const i = index++;
        if (!(i in slots)) slots[i] = initial;
        return [slots[i], value => { if (slots[i] !== value) { slots[i] = value; changed = true; } }];
      },
      useEffect(effect, deps) {
        const i = index++;
        if (!slots[i] || deps.some((v,j) => slots[i][j] !== v)) { slots[i] = deps; effects.push(effect); }
      },
      useRef(initial) { const i = index++; return slots[i] ?? (slots[i] = {current: initial}); },
    };
    const jsx = (type, props) => ({type, props});
    const search = '?orderId=' + order + (route === 'reservation' || historical ? '&requestId=' + wrongOrder : '');
    const { PaymentResultPage } = load('roles/driver/payments/PaymentResultPage.tsx', {
      react, 'react/jsx-runtime': { jsx, jsxs: jsx },
      'react-router-dom': {useNavigate() {}}, '../../../components/brand/BrandLogo': {},
      '../../../context/AppContext': {useApp: () => ({authReady:true, user:{id:'me',role:'driver'}})},
      '../../../lib/authApi': {getSessionGeneration: () => 1}, '../../../lib/formatStatus': {formatStatus: v => v},
      './payment-checkout.css': {},
      './MonthlyPassCheckoutReturn': {},
      '../../../lib/monthlyPassConfirmation': {readMonthlyPassReturn: () => null},
      '../../../lib/reservationConfirmationToast': {announceReservationConfirmation() {}},
      '../../../lib/reservationsApi': {reservationsApi:{requestForOrder:async id => {
        operationsReads++;
        assert.equal(id, order);
        return {requestId: route === 'foreign-account' ? null : requestId};
      }}},
      '../../../lib/paymentApi': {isPaymentOrderId: v => typeof v === 'string' && v.length === 36,
        classifyPaymentStatus: () => route === 'legacy-failed' ? 'failed' : route === 'legacy-reservation' ? 'success' : 'pending', paymentApi: {
          orderReservation: async id => {
            assert.equal(id, order); lookups++;
            if (route === 'lookup-unavailable') throw new Error('Unavailable');
            if (historical) return {state:'HISTORICAL', reservationId:historicalReservationId, orderId:route === 'foreign-order' ? wrongOrder : order};
            if (route === 'closed-fence') return {state:'CLOSED', reservationId:requestId, orderId:null};
            return route === 'reservation' ? {state:'PAID', reservationId:requestId, orderId:order} : {state:'STANDALONE', reservationId:null, orderId:order};
          },
          rememberedCheckout: () => ({paymentTransactionId: order, standalone: route === 'standalone'}),
          status: async () => { reads++; return {orderId:order,status:'PENDING',amount:1}; },
        }},
      '../../../lib/reservationProgress': {useReservationProgress: id => {
        subscribed = id; return {snapshot, connected:true};
      }},
    }, {URLSearchParams, window:{location:{search},setTimeout() {timers++;}, clearTimeout() {}},
      sessionStorage:{getItem: () => null}});
    const component = PaymentResultPage().type;
    do {
      index = 0; changed = false; tree = component();
      for (const effect of effects.splice(0)) effect();
      await new Promise(resolve => setImmediate(resolve));
    } while (changed);
    assert.equal(reads, 1, route);
    assert.equal(lookups, 1, route);
    assert.equal(subscribed ?? null, ['reservation', 'legacy-reservation', 'legacy-failed'].includes(route) ? requestId : null, route);
    assert.equal(operationsReads, historical && route !== 'foreign-order' ? 1 : 0, route);
    assert.equal(timers, route.endsWith('standalone') ? 1 : 0, route);
    const heading = node => Array.isArray(node) ? node.map(heading).find(Boolean) :
      node?.type === 'h1' ? node.props.children : node?.props && heading(node.props.children);
    if (route === 'legacy-reservation') {
      const waiting = 'Payment received. Awaiting reservation confirmation.';
      assert.equal(heading(tree), waiting);
      const matching = {requestId, reservationId:historicalReservationId, orderId:order, reservationState:'CONFIRMED'};
      for (const wrong of [{reservationId:requestId}, {requestId:wrongOrder}, {orderId:wrongOrder}]) {
        snapshot = {...matching, ...wrong};
        index = 0; assert.equal(heading(component()), waiting);
      }
      snapshot = matching;
      index = 0; assert.equal(heading(component()), 'Reservation confirmed');
    }
    if (route === 'legacy-failed') {
      snapshot = {requestId, reservationId:historicalReservationId, orderId:order, reservationState:'CONFIRMED'};
      index = 0; tree = component();
      assert.equal(heading(tree), 'Payment not completed');
      assert.doesNotMatch(JSON.stringify(tree), /CONFIRMED/);
    }
    if (route === 'closed-fence') assert.equal(heading(tree), 'Reservation payment order closed');
    if (route === 'reservation') {
      assert.equal(heading(tree), 'Payment is still processing');
      snapshot = {requestId, reservationId:order, orderId:null, reservationState:'CONFIRMED'};
      index = 0; assert.equal(heading(component()), 'Payment is still processing');
      snapshot = {...snapshot, reservationId:requestId};
      index = 0; tree = component();
      assert.equal(heading(tree), 'Reservation confirmed');
      assert.doesNotMatch(JSON.stringify(tree), /Payment successful/);
      snapshot = {...snapshot, reservationState:'EXPIRED'};
      index = 0; assert.equal(heading(component()), 'Reservation expired');
    }
  }
});
