const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const test = require('node:test');
const ts = require('../../FE/node_modules/typescript');
function load(key = 'synthetic-browser-key') {
  const source = fs.readFileSync(path.join(__dirname, '../../FE/src/lib/assistantPlaceSearch.ts'), 'utf8')
    .replace('import.meta.env.VITE_MAPTILER_API_KEY', JSON.stringify(key));
  const context = { exports: {}, URLSearchParams, Error, Number, Math };
  vm.runInNewContext(ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText, context);
  return context.exports;
}
const feature = (n, center = [106.765432, 11.234567]) => ({ center, text: `Synthetic ${n}`, place_name: `Synthetic address ${n}`, place_type: ['poi'] });
test('MapTiler URL encodes browser-only place and enforces VN, locale, types, five and GPS proximity', async () => {
  const api = load();
  let count = 0;
  const places = await api.searchAssistantPlaces(' Điểm Tổng Hợp / A? ', { signal: new AbortController().signal, locale: 'en',
    proximity: { latitude: 11.234567, longitude: 106.765432, source: 'gps' }, fetcher: async (url, options) => {
      count++;
      const parsed = new URL(url);
      assert.equal(parsed.origin, 'https://api.maptiler.com');
      assert.equal(parsed.pathname, '/geocoding/' + encodeURIComponent('Điểm Tổng Hợp / A?') + '.json');
      assert.deepEqual(Object.fromEntries(parsed.searchParams), { key: 'synthetic-browser-key', country: 'vn', language: 'en', types: 'poi,address', limit: '5', proximity: '106.765432,11.234567' });
      assert.equal(options.credentials, 'omit'); assert.ok(options.signal);
      return { ok: true, json: async () => ({ features: [feature(1)] }) };
    } });
  assert.equal(count, 1); assert.equal(places[0].distanceMeters, 0);
  assert.deepEqual(JSON.parse(JSON.stringify(places[0].origin)), { latitude: 11.234567, longitude: 106.765432, source: 'manual' });
});
test('invalid centers, types and labels are rejected; no fabricated point; at most five results', async () => {
  const api = load();
  const places = await api.searchAssistantPlaces('Synthetic', { signal: new AbortController().signal, fetcher: async () => ({ ok: true,
    json: async () => ({ features: [null, {}, feature(1, [Infinity, 0]), feature(2, [0, 91]), feature(3, ['106', 11]),
      { ...feature(4), place_type: ['country'] }, { ...feature(5), place_name: '' }, ...Array.from({ length: 7 }, (_, i) => feature(i))] }) }) });
  assert.equal(places.length, 5); assert.ok(places.every(p => p.origin.source === 'manual'));
});
test('missing key never fetches; provider failure exposes only a fixed safe error', async () => {
  await assert.rejects(load('').searchAssistantPlaces('Synthetic', { signal: new AbortController().signal, fetcher: () => assert.fail('No key') }), /PLACE_KEY_MISSING/);
  for (const fetcher of [async () => ({ ok: false }), async () => { throw Error('https://provider.invalid?key=synthetic-private'); }, async () => ({ ok: true, json: async () => null })])
    await assert.rejects(load().searchAssistantPlaces('Synthetic', { signal: new AbortController().signal, fetcher }), error => error.message === 'PLACE_SEARCH_UNAVAILABLE');
});
test('external abort reaches fetch and discards late JSON instead of returning a point', async () => {
  const controller = new AbortController();
  await assert.rejects(load().searchAssistantPlaces('Synthetic', { signal: controller.signal, fetcher: async (_url, options) => {
    assert.equal(options.signal, controller.signal); controller.abort();
    return { ok: true, json: async () => ({ features: [feature(1)] }) };
  } }), error => error.name === 'AbortError');
});
test('structured action validates bounds and preserves parameters without the place in continuation', () => {
  const api = load();
  assert.equal(api.assistantPlaceAction({ type: 'origin_place_query', query: 'a'.repeat(101), searchMessage: 'find car parking' }), null);
  assert.equal(api.assistantPlaceAction({ type: 'origin_place_query', query: 'Synthetic' }), null);
  const result = api.assistantPlaceAction({ Type: 'origin_place_query', Query: 'Synthetic', SearchMessage: 'find car parking radius=2 sort=distance' });
  assert.equal(result.searchMessage, 'find car parking radius=2 sort=distance');
});

test('place language follows the search without exposing an EN/VI control', () => {
  const api = load();
  for (const [message, expected] of [['find car parking near Synthetic', 'en'], ['tìm bãi ô tô gần Synthetic', 'vi'],
    ['Answer in English: tìm bãi ô tô gần Synthetic', 'en'], ['Synthetic place', 'vi']])
    assert.equal(api.assistantPlaceLocale(message), expected);
});

test('only explicit current-location wording requests GPS; place names and general FAQ do not', () => {
  const api = load();
  for (const message of ['tìm bãi ô tô gần tôi', 'dựa vào vị trí của tôi', 'find car parking near me', 'use my current location'])
    assert.equal(api.assistantUsesCurrentLocation(message), true);
  for (const message of ['tìm bãi ô tô gần Synthetic Center', 'SmartPark là gì?', 'bãi đóng cửa thì sao'])
    assert.equal(api.assistantUsesCurrentLocation(message), false);
});

test('vehicle quick replies preserve filters, time and literal named sites while resolving category ambiguity', () => {
  const api = load();
  assert.equal(api.assistantSearchWithVehicle('tìm bãi gần tôi radius=2 sort=distance', 'CAR'), 'tìm bãi ô tô gần tôi radius=2 sort=distance');
  assert.equal(api.assistantSearchWithVehicle('find car motorcycle parking radius=2', 'MOTORCYCLE').replace(/\s+/g, ' '), 'find motorcycle parking radius=2');
  const named = api.assistantSearchWithVehicle('tìm bãi tên Synthetic Car Palace from=2032-02-29T08:00:00+07:00 to=2032-02-29T10:00:00+07:00', 'CAR');
  assert.match(named, /^tìm bãi tên Synthetic Car Palace from=/); assert.match(named, / to=2032/); assert.match(named, /cho ô tô/);
  assert.equal(api.assistantSearchWithVehicle('tìm bãi tên Huy', 'CAR'), 'tìm bãi tên Huy cho ô tô');
  assert.equal(api.assistantSearchWithVehicle('find parking named Cancel Hall', 'CAR'), 'find parking named Cancel Hall for car');
  assert.equal(api.assistantVehicleQuery({ type: 'parking_vehicle_query', searchMessage: 'tìm bãi gần tôi' }), 'tìm bãi gần tôi');
  assert.equal(api.assistantVehicleQuery({ type: 'parking_vehicle_query', searchMessage: 'S'.repeat(4001) }), null);
});
