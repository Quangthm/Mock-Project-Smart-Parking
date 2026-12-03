const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');
const ts = require('../../FE/node_modules/typescript');

const fixturesDir = path.join(__dirname, '../../FE/src/fixtures');

/**
 * Same harness as operational-layout-adapter.test.cjs: transpile the real TS
 * module to CommonJS, run it in a vm, and stub every import by name.
 */
function load(file, imports, replacements = {}, globals = {}) {
  let source = fs.readFileSync(path.join(__dirname, '../../FE/src', file), 'utf8')
    .replace(/import\.meta\.env\.\w+/g, 'undefined');
  for (const [from, to] of Object.entries(replacements)) source = source.split(from).join(to);
  const js = ts.transpileModule(source, {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, jsx: ts.JsxEmit.ReactJSX },
  }).outputText;
  const context = {
    exports: {},
    Error,
    Promise,
    ...globals,
    require: name => {
      if (!(name in imports)) throw new Error(`Unexpected import: ${name}`);
      return imports[name];
    },
  };
  vm.runInNewContext(js, context);
  return context.exports;
}

const globals = { URLSearchParams, AbortSignal };
const imports = {
  './authApi': { request: async () => { throw new Error('public search must not use auth'); } },
  './reservationsApi': { reservationServer: 'https://operations.test' },
};
const status = { freshness: 'fresh', reason: null };
function foundSite(availability = {}) {
  return {
    siteId: '9a1218db-b10f-4745-9d35-f2846dfc320f', name: 'Demo parking', address: 'Demo address',
    latitude: 10.77, longitude: 106.69, lotType: 'basement', supportedVehicleTypes: ['CAR'], distanceMeters: 1200,
    availability: { kind: 'current', availableCount: 3, minimumAvailableCount: 3, countQuality: 'exact',
      asOf: '2026-12-02T12:00:00Z', reason: null, ...availability },
    price: { kind: 'tariff', amountVnd: 0, billingUnit: 'hour' },
    fieldStatus: { facility: status, availability: status, price: status },
  };
}

test('public discovery search encodes canonical filters and sends no credentials', async () => {
  const item = foundSite();
  let sent;
  const api = load('lib/driverDiscoveryApi.ts', imports, {}, {
    ...globals, fetch: async (url, options) => {
      sent = { url: new URL(url), options };
      return { ok: true, json: async () => ({ success: true, data: { items: [item], nextCursor: 'page+2', asOf: item.availability.asOf } }) };
    },
  });
  const result = await api.searchDiscoveryLots({
    lat: 10.77, lon: 106.69, vehicleType: 'CAR', radiusKm: 5, availableOnly: false, sort: 'price',
    lotType: 'basement', keyword: 'Bến Thành', minTotalVnd: 0, maxTotalVnd: 20000,
    startAt: '2030-12-02T12:00:00+07:00', endAt: '2030-12-02T13:00:00+07:00', cursor: 'page+1',
  });
  assert.equal(sent.url.pathname, '/api/parking-search');
  assert.equal(sent.url.searchParams.get('vehicleType'), 'CAR');
  assert.equal(sent.url.searchParams.get('availableOnly'), 'false');
  assert.equal(sent.url.searchParams.get('minTotalVnd'), '0');
  assert.equal(sent.url.searchParams.get('keyword'), 'Bến Thành');
  assert.equal(sent.url.searchParams.get('cursor'), 'page+1');
  assert.equal(sent.url.searchParams.get('offset'), null);
  assert.equal(sent.options.credentials, 'omit');
  assert.equal(sent.options.headers, undefined);
  assert.equal(result.items[0], item);
  assert.equal(result.nextCursor, 'page+2');
});

test('preserves cursor and dependency error codes for recovery', async () => {
  for (const [code, status] of [['CURSOR_EXPIRED', 409], ['SEARCH_CHANGED', 409], ['INVALID_CURSOR', 400], ['RATE_LIMITED', 429], ['DEPENDENCY_TIMEOUT', 504]]) {
    const api = load('lib/driverDiscoveryApi.ts', imports, {}, {
      ...globals, fetch: async () => ({ ok: false, status, json: async () => ({ success: false, code }) }),
    });
    await assert.rejects(api.searchDiscoveryLots({ lat: 10.77, lon: 106.69, vehicleType: 'CAR' }),
      error => error.code === code && error.status === status);
  }
});

test('historical origin uses the Driver endpoint without caller-supplied identity', async () => {
  let args;
  const api = load('lib/driverDiscoveryApi.ts', { ...imports, './authApi': { request: async (...input) => {
    args = input;
    return { success: true, data: null };
  } } }, {}, globals);
  const { signal } = new AbortController();
  assert.equal(await api.getLastBookedLocation(signal), null);
  assert.equal(args[0], '/me/discovery/last-booked-location');
  assert.equal(args[2], undefined);
  assert.equal(args[6].signal, signal);
});

test('distinguishes exact zero, closed, unknown and stale and preserves zero tariff', () => {
  const api = load('lib/driverDiscoveryApi.ts', imports, {}, globals);
  assert.equal(api.discoveryAvailabilityLabel(foundSite()), '3 spaces available');
  assert.equal(api.discoveryAvailabilityLabel(foundSite({ availableCount: 0, minimumAvailableCount: 0 })), 'No spaces available');
  assert.equal(api.discoveryAvailabilityLabel(foundSite({ availableCount: 0, minimumAvailableCount: 0, reason: 'closed' })), 'Closed');
  assert.equal(api.discoveryAvailabilityLabel(foundSite({ availableCount: null, minimumAvailableCount: null, countQuality: 'unknown' })), 'Availability unknown');
  const site = foundSite();
  site.fieldStatus.availability = { freshness: 'stale', reason: 'stale' };
  assert.equal(api.discoveryAvailabilityLabel(site), 'Availability out of date');
  assert.equal(api.discoveryPriceLabel(site), '0 VND / hour');
  site.price = { kind: 'estimate', amountVnd: 20000, billingUnit: 'total' };
  assert.equal(api.discoveryPriceLabel(site), '20,000 VND estimated total');
  site.price = null;
  assert.equal(api.discoveryPriceLabel(site), 'Price unavailable');
  assert.equal(api.buildExternalDirectionsUrl(10.7721, 106.698), 'https://www.google.com/maps/dir/?api=1&destination=10.7721,106.698');
});

test('renders a certified minimum without implying an exact count or fullness', () => {
  const api = load('lib/driverDiscoveryApi.ts', imports, {}, globals);
  const site = foundSite({ availableCount: null, minimumAvailableCount: 8, countQuality: 'lowerBound' });
  const positive = api.discoveryAvailabilityPresentation(site);
  assert.equal(positive.label, 'At least 8 spaces available');
  assert.equal(positive.marker, '8+');
  assert.equal(positive.level, 'open');
  site.availability.minimumAvailableCount = 0;
  const zero = api.discoveryAvailabilityPresentation(site);
  assert.equal(zero.label, 'Availability unconfirmed');
  assert.equal(zero.marker, '?');
  assert.equal(zero.level, 'unknown');
  site.fieldStatus.availability = { freshness: 'stale', reason: 'stale' };
  assert.equal(api.discoveryAvailabilityLabel(site), 'Availability out of date');
});

test('rejects contradictory or outdated public count shapes', async () => {
  for (const availability of [{ countQuality: undefined }, { countQuality: 'lowerBound', availableCount: 1 },
    { countQuality: 'exact', minimumAvailableCount: 4 }, { countQuality: 'unknown', minimumAvailableCount: null }]) {
    const api = load('lib/driverDiscoveryApi.ts', imports, {}, {
      ...globals, fetch: async () => ({ ok: true, status: 200, json: async () =>
        ({ success: true, data: { items: [foundSite(availability)] } }) }),
    });
    await assert.rejects(api.searchDiscoveryLots({lat: 10.77, lon: 106.69, vehicleType: 'CAR'}));
  }
});

const slotsOperationalEnvelope = JSON.parse(
  fs.readFileSync(path.join(fixturesDir, 'slots-operational-fixture.json'), 'utf8'),
);

test('maps an operational-layout projection into a bookable driver lot (Note 3)', () => {
  // Pure mapper only: no imports to stub, so the Node harness loads it directly.
  const mapping = load('lib/driverSlotMapping.ts', {});
  const projection = slotsOperationalEnvelope.data;
  const mapped = mapping.mapOperationalLayoutSlots(projection.slots);

  assert.equal(mapped.length, projection.slots.length);

  // id/number/floor/status come from the contract axes, never formatSlotLabel.
  const first = mapped[0];
  const firstSource = projection.slots[0];
  assert.equal(first.id, firstSource.slotId);
  assert.equal(first.number, firstSource.slotCode);
  assert.equal(first.number, 'CarParkingSpace_001');
  assert.equal(first.floor, 1); // "Floor_G" has no digit -> default 1
  assert.equal(first.status, 'available'); // AVAILABLE + UNRESERVED

  // floorCode digits drive the floor number, default 1.
  assert.equal(mapping.driverSlotFloor('Floor 3'), 3);
  assert.equal(mapping.driverSlotFloor('Floor_G'), 1);
  assert.equal(mapping.driverSlotFloor(undefined), 1);

  // Reservation/physical axes follow the operatorApi fail-closed convention.
  assert.equal(mapped.find((slot) => slot.number === 'CarParkingSpace_002').status, 'reserved');
  assert.equal(mapped.find((slot) => slot.number === 'CarParkingSpace_004').status, 'reserved'); // BACKUP
  assert.equal(mapped.find((slot) => slot.number === 'CarParkingSpace_009').status, 'disabled'); // UNKNOWN

  // A lot resolved from the projection must report availability and be bookable.
  const availableCount = mapped.filter((slot) => slot.status === 'available').length;
  assert.ok(availableCount > 0);

  const lot = {
    id: projection.siteId,
    status: 'active',
    slots: mapped,
    totalSlots: projection.metrics.totalPhysicalCapacity,
  };
  const canBook = lot.status === 'active' && availableCount > 0;
  assert.equal(canBook, true);
});

test('D12 resolves real CAR slots for the exact site and rejects mismatched or unsupported sites', async () => {
  const layout = structuredClone(slotsOperationalEnvelope.data);
  let requestedId, requestedCategory;
  const entry = load('roles/driver/booking/bookingEntry.ts', {
    '../../../lib/driverSlotMapping': load('lib/driverSlotMapping.ts', {}),
    '../../../lib/parkingApi': { parkingApi: { operationalLayout: async (id, options) => {
      requestedId = id;
      requestedCategory = options.vehicleType;
      return layout;
    } } },
  });
  layout.slots[0].isBookable = false;
  const result = await entry.resolveBookingSite({ siteId: layout.siteId, vehicleType: 'CAR' });
  assert.equal(requestedId, layout.siteId);
  assert.equal(requestedCategory, 'CAR');
  assert.equal(result.slots[0].id, layout.slots[0].slotId);
  assert.equal(result.slots[0].status, 'disabled');
  assert.equal(result.type, undefined);
  for (const [lotType, expected] of [['outdoor', 'outdoor'], ['basement', 'basement'], ['multi_storey', 'multi-storey']]) {
    const site = await entry.resolveBookingSite({ siteId: layout.siteId, vehicleType: 'CAR', lotType });
    assert.equal(site.type, expected);
    assert.equal(site.slots[0].id, layout.slots[0].slotId);
  }
  await assert.rejects(entry.resolveBookingSite({ siteId: foundSite().siteId, vehicleType: 'CAR' }), /could not be verified/);
  await assert.rejects(entry.resolveBookingSite({ siteId: layout.siteId, vehicleType: 'MOTORCYCLE' }), /valid parking site/);
  assert.equal(entry.validBookingTimes('2050-12-02T10:00', '2050-12-02T11:00'), null);
  assert.ok(entry.validBookingTimes('2050-12-02T10:00:00+07:00', '2050-12-02T11:00:00+07:00'));
});
test('Guest Map reads only public search, restarts expired cursors and emits a real site intent', async () => {
  const hooks = [];
  const frames = new Map();
  let index, nextFrame = 0;
  const react = {
    useState(initial) {
      const i = index++;
      if (!(i in hooks)) hooks[i] = typeof initial === 'function' ? initial() : initial;
      return [hooks[i], value => { hooks[i] = typeof value === 'function' ? value(hooks[i]) : value; }];
    },
    useRef(initial) { const i = index++; return hooks[i] ??= { current: initial }; },
    useMemo(factory, deps) {
      const i = index++;
      if (!hooks[i] || deps.some((value, j) => !Object.is(value, hooks[i].deps[j]))) hooks[i] = { deps, value: factory() };
      return hooks[i].value;
    },
    useEffect(effect, deps) {
      const i = index++;
      if (!hooks[i] || deps.some((value, j) => !Object.is(value, hooks[i].deps[j]))) {
        hooks[i]?.stop?.();
        hooks[i] = { deps, stop: effect() };
      }
    },
  };
  function nodes(node) {
    if (Array.isArray(node)) return node.flatMap(nodes);
    return node?.props ? [node, ...nodes(node.props.children)] : [];
  }
  const jsx = (type, props) => ({ type, props });
  const requests = [];
  const item = foundSite({ availableCount: null });
  const discovery = load('lib/driverDiscoveryApi.ts', imports, {}, globals);
  const Details = () => null;
  const component = load('roles/driver/parking/FindParking.tsx', {
    react, 'react/jsx-runtime': { jsx, jsxs: jsx },
    '@maptiler/sdk': {}, '@maptiler/sdk/dist/maptiler-sdk.css': {}, animejs: {},
    '../../../components/ui/RoundedSelect': { RoundedSelect: 'select' },
    '../../../components/ui/PageHeader': {},
    '../../../components/icon/UntitledIcon': {},
    '../../../context/AppContext': { useApp: () => ({ theme: 'light' }) },
    '../../../lib/parkingCoordinates': load('lib/parkingCoordinates.ts', {}),
    '../../../lib/routingApi': {},
    './ParkingDetailsPanel': { ParkingDetailsPanel: Details },
    '../../../lib/driverDiscoveryApi': {
      ...discovery,
      getLastBookedLocation: () => { throw new Error('Guest must not read booking history'); },
      searchDiscoveryLots: async params => {
        requests.push(params);
        if (params.cursor) throw new discovery.DiscoveryError('CURSOR_EXPIRED', 409);
        return { items: [item], nextCursor: requests.length === 1 ? 'cursor-1' : null };
      },
    },
  }, {}, {
    AbortController, navigator: {},
    requestAnimationFrame: callback => { frames.set(++nextFrame, callback); return nextFrame; },
    cancelAnimationFrame: id => frames.delete(id),
    window: { addEventListener() {}, removeEventListener() {}, setTimeout() {}, clearTimeout() {}, matchMedia: () => ({ matches: false }) },
  }).FindParking;
  let booking;
  const onBook = intent => { booking = intent; };
  const render = () => { index = 0; return nodes(component({ guest: true, onBook })); };
  const flush = async () => {
    const pending = [...frames.values()];
    frames.clear();
    pending.forEach(callback => callback());
    await new Promise(resolve => setImmediate(resolve));
  };

  render(); await flush();
  const findButton = (tree, label) => tree.find(node => node.type === 'button' && node.props.children === label);
  findButton(render(), 'Search this area').props.onClick();
  render().find(node => node.type === 'select' && node.props['aria-label'] === 'Vehicle type').props.onChange({ target: { value: 'CAR' } });
  render(); await flush();
  assert.equal(requests.length, 1);
  assert.equal(requests[0].vehicleType, 'CAR');
  const result = render().find(node => node.type === 'button' && node.props.className === 'find-parking-result');
  result.props.onClick();
  const details = render().find(node => node.type === Details);
  assert.equal(details.props.guest, true);
  assert.equal(details.props.canBook, true, 'Unknown availability does not prevent reviewing a booking');
  details.props.onBook();
  assert.equal(booking.siteId, item.siteId);
  assert.equal(booking.vehicleType, 'CAR');
  assert.equal(booking.lotType, item.lotType);
  assert.equal(Object.hasOwn(booking, 'slotId'), false);
  findButton(render(), 'Load more').props.onClick();
  await flush();
  assert.equal(requests.length, 3);
  assert.equal(requests[1].cursor, 'cursor-1');
  assert.equal(requests[2].cursor, undefined);
  assert.equal(render().filter(node => node.type === 'button' && node.props.className?.startsWith('find-parking-result') &&
    node.props.className !== 'find-parking-result-count').length, 1);
});
