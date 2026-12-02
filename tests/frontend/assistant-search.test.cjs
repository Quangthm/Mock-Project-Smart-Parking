const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const test = require('node:test');
const ts = require('../../FE/node_modules/typescript');
const root = path.join(__dirname, '../../FE/src');
const compile = file => ts.transpileModule(fs.readFileSync(path.join(root, file), 'utf8').replace('import.meta.env.VITE_MAPTILER_API_KEY', '"synthetic-browser-key"'), {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, jsx: ts.JsxEmit.ReactJSX },
}).outputText;
const cardExports = {};
vm.runInThisContext(`(function(exports) {${compile('lib/assistantParkingCard.ts')}\n})`)(cardExports);
const bookingExports = {};
vm.runInThisContext(`(function(exports) {${compile('lib/assistantBookingPreview.ts')}\n})`)(bookingExports);
const placeExports = {};
vm.runInThisContext(`(function(exports) {${compile('lib/assistantPlaceSearch.ts')}\n})`)(placeExports);
const uuid = '11111111-1111-4111-8111-111111111111';
const card = (kind = 'current', count = 3, freshness = 'fresh', price = null, priceFreshness = 'unknown', reason = null) => ({
  type: 'parking', vehicleType: 'CAR', startAt: kind === 'interval' ? '2032-02-29T08:00:00+07:00' : null,
  endAt: kind === 'interval' ? '2032-02-29T10:00:00+07:00' : null, asOf: '2032-02-28T00:00:00Z',
  parking: { siteId: uuid, name: 'Synthetic site', address: 'Synthetic address',
    availability: { kind, availableCount: count, reason }, price,
    fieldStatus: { facility: { freshness: 'fresh' }, availability: { freshness }, price: { freshness: priceFreshness } } },
});
const settle = () => new Promise(resolve => setImmediate(resolve));

for (const [kind, count, freshness, reason, expected] of [
  ['current', 3, 'fresh', null, /tiếp nhận thêm 3 xe thông thường/],
  ['interval', 3, 'fresh', null, /toàn bộ khung giờ: 3 xe/],
  ['current', 0, 'fresh', null, /Không còn khả năng tiếp nhận/],
  ['interval', 0, 'fresh', null, /Không còn khả năng đặt cho toàn bộ/],
  ['current', null, 'unknown', null, /Chưa xác định.*không có nghĩa là hết chỗ/],
  ['current', null, 'stale', null, /đã cũ.*không có nghĩa là hết chỗ/],
  ['current', 0, 'fresh', 'closed', /đóng cửa/],
]) test(`S07/S08/S09/S10 card ${kind} ${count} ${freshness} ${reason}`, () => {
  const result = cardExports.assistantParkingCard(card(kind, count, freshness, null, 'unknown', reason));
  assert.match(result.capacity, expected);
  assert.match(result.pricing, /Chưa có giá/);
  assert.equal(result.selection.siteId, uuid);
});

for (const [minimum, freshness, expected] of [
  [3, 'fresh', /Ít nhất 3 xe.*không phải số chỗ chính xác/],
  [0, 'fresh', /Chưa xác định.*không có nghĩa là hết chỗ/],
  [3, 'stale', /đã cũ.*không có nghĩa là hết chỗ/],
]) test(`six-field lower bound ${minimum} ${freshness} never becomes an exact count`, () => {
  const value = card('current', null, freshness);
  Object.assign(value.parking.availability, { minimumAvailableCount: minimum, countQuality: 'lowerBound' });
  assert.match(cardExports.assistantParkingCard(value).capacity, expected);
});

test('S15 tariff/hour, estimate/total and genuine zero retain meaning; stale/missing are never zero', () => {
  const price = (kind, amountVnd, billingUnit) => ({ kind, amountVnd, billingUnit });
  assert.match(cardExports.assistantParkingCard(card('current', 3, 'fresh', price('tariff', 0, 'hour'), 'fresh')).pricing, /0 ₫\/giờ/);
  assert.match(cardExports.assistantParkingCard(card('interval', 3, 'fresh', price('estimate', 20000, 'total'), 'fresh')).pricing, /Ước tính tổng.*chưa phải báo giá/);
  assert.doesNotMatch(cardExports.assistantParkingCard(card('current', null, 'stale', null, 'stale')).pricing, /0/);
  assert.equal(cardExports.assistantParkingCard(card('interval')).selection.startAt, '2032-02-29T08:00:00+07:00');
});

function fixture({ geolocation, cards = [], send, actions = [], result, placeSearch } = {}) {
  const slots = [], effects = [], requests = [], placeQueries = [];
  let cursor = 0, tree, writes = 0, generation = 1;
  const react = {
    useState(initial) { const index = cursor++; if (!(index in slots)) slots[index] = typeof initial === 'function' ? initial() : initial;
      return [slots[index], value => { writes++; slots[index] = typeof value === 'function' ? value(slots[index]) : value; }]; },
    useRef(initial) { const index = cursor++; return slots[index] ??= { current: initial }; },
    useId() { cursor++; return 'reset-title'; },
    useSyncExternalStore() { cursor++; return generation; },
    useEffect(effect, deps) { const index = cursor++, previous = slots[index];
      if (!previous || deps.some((d, i) => d !== previous.deps[i])) effects.push(() => { previous?.cleanup?.(); slots[index] = { deps, cleanup: effect() }; }); },
    useLayoutEffect(effect, deps) { return this.useEffect(effect, deps); },
  };
  // React destructures hooks, so avoid relying on a receiver for the layout hook.
  react.useLayoutEffect = react.useEffect;
  let conversation = { id: uuid, title: 'Chat 1', createdAt: '2026-12-01T12:00:00Z', revision: 0, locale: 'vi' };
  const history = () => ({ items: cards.length ? [{ id: uuid, role: 'assistant', content: 'Synthetic results', cards, actions: [], sources: [] }] : [],
    conversation, nextCursor: null, activeRequestClientMessageId: null });
  const api = {
    capabilities: async () => ({ enabled: true }), conversations: async () => ({ items: [conversation] }), history: async () => history(),
    create: async () => conversation,
    send: async (_id, body) => { requests.push(JSON.parse(JSON.stringify(body))); return send ? send(body) : { state: 'completed', answer: { actions, outcome: 'clarification' } }; },
    result: async () => { if (result) return result(); const e = new AuthApiError(); e.status = 404; throw e; },
  };
  class AuthApiError extends Error {}
  const jsx = (type, props) => typeof type === 'function' ? type(props) : ({ type, props });
  const context = { exports: {}, Error, Number, navigator: { geolocation }, AbortController,
    crypto: { randomUUID: () => uuid },
    localStorage: { setItem: () => assert.fail('must not persist coordinates') },
    document: { hidden: false, addEventListener() {}, removeEventListener() {} },
    window: { setTimeout: () => 1, clearTimeout() {}, setInterval: () => 1, clearInterval() {}, addEventListener() {}, removeEventListener() {},
      history: { pushState: () => assert.fail('must not put coordinates in URL') } },
    require(name) {
      if (name === 'react') return react;
      if (name === 'react/jsx-runtime') return { jsx, jsxs: jsx };
      if (name === '../../lib/assistantApi') return { assistantApi: api, assistantConfigured: true };
      if (name === '../../lib/assistantParkingCard') return cardExports;
      if (name === '../../lib/authApi') return { AuthApiError, getAuthSessionGeneration: () => generation, subscribeAuthSession() {} };
      if (name === '../../lib/assistantBookingPreview') return bookingExports;
      if (name === '../icon/UntitledIcon') return { UntitledIcon: 'icon' };
      if (name === '../../lib/assistantPlaceSearch') return {
        ...placeExports,
        searchAssistantPlaces: async (query, options) => { placeQueries.push(query); return placeSearch ? placeSearch(query, options) : [{ id: 'synthetic', name: 'Synthetic place', address: 'Synthetic address', origin: { latitude: 11.234567, longitude: 106.765432, source: 'manual' } }]; },
      };
      if (name === './AssistantHistoryPanel') { const module = { ...context, exports: {} }; vm.runInNewContext(compile('components/chat/AssistantHistoryPanel.tsx'), module); return module.exports; }
      if (name === './AssistantLocationPicker') {
        const module = { ...context, exports: {} };
        vm.runInNewContext(compile('components/chat/AssistantLocationPicker.tsx'), module);
        return module.exports;
      }
      throw Error('Unexpected import: ' + name);
    },
  };
  vm.runInNewContext(compile('components/chat/DriverChatbot.tsx'), context);
  const render = () => { cursor = 0; tree = context.exports.DriverChatbot({}); effects.splice(0).forEach(e => e()); return tree; };
  const nodes = (node, out = []) => { if (Array.isArray(node)) node.forEach(n => nodes(n, out));
    else if (node && typeof node === 'object') { out.push(node); nodes(node.props?.children, out); } return out; };
  const text = node => Array.isArray(node) ? node.map(text).join(' ') : node && typeof node === 'object' ? text(node.props?.children) : typeof node === 'string' || typeof node === 'number' ? String(node) : '';
  const button = label => nodes(render()).find(n => n.type === 'button' && (n.props['aria-label'] === label || text(n) === label));
  const change = (label, value) => nodes(render()).find(n => n.type === 'input' && n.props['aria-label'] === label).props.onChange({ target: { value } });
  const submit = value => { change('Câu hỏi', value); nodes(render()).filter(n => n.type === 'form' && !n.props.method).at(-1).props.onSubmit({ preventDefault() {} }); };
  async function open() { render(); await settle(); button('Trợ lý · Lịch sử').props.onClick(); render(); await settle(); render(); }
  return { open, button, change, submit, requests, placeQueries, text: () => text(render()), nodes: () => nodes(render()), render,
    replaceConversation: () => { conversation = { ...conversation, id: '22222222-2222-4222-8222-222222222222', title: 'Chat 2' }; },
    switchAccount: () => { generation++; }, unmount: () => slots.forEach(s => s?.cleanup?.()), get writes() { return writes; } };
}

test('S02 GPS sends structured origin and never appends location to the message', async () => {
  let success, options;
  const f = fixture({ geolocation: { getCurrentPosition(ok, _fail, settings) { success = ok; options = settings; } } });
  await f.open(); f.submit('tìm bãi ô tô gần tôi'); await settle(); f.render();
  assert.equal(options.timeout, 10000); assert.equal(options.maximumAge, 0);
  success({ coords: { latitude: 10.123456, longitude: 105.654321 } });
  await settle();
  assert.deepEqual(f.requests[1].origin, { latitude: 10.123456, longitude: 105.654321, source: 'gps' });
  assert.equal(f.requests[1].message, 'tìm bãi ô tô gần tôi');
});

for (const [code, expected] of [[1, /từ chối/], [2, /Không lấy được/], [3, /hết giờ/]]) test(`S02 GPS error ${code} offers a manual choice`, async () => {
  const f = fixture({ geolocation: { getCurrentPosition(_ok, fail) { fail({ code }); } } });
  await f.open(); f.submit('tìm bãi ô tô gần tôi'); await settle(); f.render(); assert.match(f.text(), expected);
  assert.equal(f.requests.length, 1); assert.equal(f.requests[0].origin, undefined);
});

test('S02 unsupported browser does not invent an origin', async () => {
  const f = fixture(); await f.open(); f.submit('tìm bãi ô tô gần tôi'); await settle(); f.render();
  assert.match(f.text(), /không hỗ trợ/);
});

test('S04 unified composer manual choice wins over late GPS success and error', async () => {
  let success, failure;
  const f = fixture({ geolocation: { getCurrentPosition(ok, fail) { success = ok; failure = fail; } } });
  await f.open(); f.submit('tìm bãi ô tô gần tôi'); await settle(); f.render();
  f.button('Nhập địa điểm').props.onClick(); f.submit('Synthetic place'); f.render(); await settle();
  f.button('Chọn Synthetic place — Synthetic address').props.onClick();
  success({ coords: { latitude: 10, longitude: 105 } }); failure({ code: 1 });
  assert.match(f.text(), /Đang tìm quanh:.*Synthetic place/);
  await settle();
  assert.deepEqual(f.requests.at(-1).origin, { latitude: 11.234567, longitude: 106.765432, source: 'manual' });
});

test('GPS callbacks after logout/unmount cannot write state', async () => {
  let success;
  const f = fixture({ geolocation: { getCurrentPosition(ok) { success = ok; } } });
  await f.open(); f.submit('tìm bãi ô tô gần tôi'); await settle(); f.render(); f.switchAccount(); f.unmount(); const before = f.writes;
  success({ coords: { latitude: 10, longitude: 105 } }); assert.equal(f.writes, before);
});

test('retry preserves original origin and client message identity', async () => {
  let calls = 0;
  const f = fixture({ send: async () => { if (calls++ === 0) return { state: 'completed', answer: { actions: [], outcome: 'clarification' } }; throw Error('lost response'); } }); await f.open();
  f.submit('tìm bãi ô tô'); await settle(); f.render();
  f.button('Nhập địa điểm').props.onClick(); f.submit('Synthetic place'); f.render(); await settle();
  f.button('Chọn Synthetic place — Synthetic address').props.onClick();
  await settle();
  f.button('Kiểm tra kết quả').props.onClick(); await settle();
  f.button('Gửi lại cùng mã').props.onClick(); await settle();
  assert.deepEqual(f.requests[2], f.requests[1]);
});

test('choosing a real site card stores selection without calling a mutation or sending another message', async () => {
  const f = fixture({ cards: [card('interval')] }); await f.open();
  f.button('Chọn bãi').props.onClick(); assert.match(f.text(), /Đã chọn\s+Synthetic site/); assert.equal(f.requests.length, 0);
  assert.ok(f.nodes().some(n => n.props['aria-label'] === 'Bãi đã chọn'));
  f.button('Bỏ chọn bãi').props.onClick(); assert.doesNotMatch(f.text(), /Đã chọn\s+Synthetic site/);
});

test('place action auto geocodes; selection retries only sanitized search with manual origin', async () => {
  const f = fixture({ actions: [{ type: 'origin_place_query', query: 'Synthetic place', searchMessage: 'tìm bãi ô tô radius=2 sort=distance' }] });
  await f.open(); f.submit('tìm bãi ô tô gần Synthetic place'); await settle(); f.render(); await settle();
  assert.ok(f.button('Chọn Synthetic place — Synthetic address'));
  f.button('Chọn Synthetic place — Synthetic address').props.onClick(); await settle();
  assert.equal(f.requests.length, 2);
  assert.equal(f.requests[1].message, 'tìm bãi ô tô radius=2 sort=distance');
  assert.equal(f.requests[1].origin.source, 'manual');
  assert.equal(f.nodes().filter(n => ['Vĩ độ', 'Kinh độ'].includes(n.props?.['aria-label'])).length, 0);
});

test('one shared composer accepts a direct place and resumes a search waiting for origin', async () => {
  const f = fixture(); await f.open(); f.submit('tìm bãi ô tô radius=2'); await settle();
  assert.equal(f.nodes().filter(n => n.type === 'input' && n.props.type !== 'datetime-local').length, 1);
  f.submit('Synthetic place'); f.render(); await settle();
  assert.equal(f.requests.length, 1, 'Bare place must never be sent to Assistant/LLM');
  f.button('Chọn Synthetic place — Synthetic address').props.onClick(); await settle();
  assert.equal(f.requests[1].message, 'tìm bãi ô tô radius=2');
  assert.equal(f.requests[1].origin.source, 'manual');
});

for (const state of ['lost', 'running']) test(`recovered ${state} request applies place action and resumes sanitized search`, async () => {
  const f = fixture({ send: async () => {
    if (state === 'lost') throw Error('lost response');
    return { state: 'running' };
  }, result: async () => ({ state: 'completed', answer: { outcome: 'clarification', actions: [
    { type: 'origin_place_query', query: 'Synthetic place', searchMessage: 'tìm bãi ô tô radius=2 sort=distance' },
  ] } }) });
  await f.open(); f.submit('tìm bãi ô tô gần Synthetic place'); await settle();
  f.button('Kiểm tra kết quả').props.onClick(); await settle(); f.render(); await settle();
  assert.ok(f.button('Chọn Synthetic place — Synthetic address')); f.button('Chọn Synthetic place — Synthetic address').props.onClick(); await settle();
  assert.equal(f.requests.length, 2);
  assert.equal(f.requests[1].message, 'tìm bãi ô tô radius=2 sort=distance');
  assert.equal(f.requests[1].origin.source, 'manual');
});

test('another place uses the only composer, keeps search filters, and never sends bare names to Assistant', async () => {
  const resume = 'tìm bãi ô tô available=true radius=2 sort=distance from=2032-02-29T08:00:00+07:00 to=2032-02-29T10:00:00+07:00';
  const f = fixture({ send: async () => ({ state: 'completed', answer: { outcome: 'clarification', actions: [
    { type: 'origin_place_query', query: 'Synthetic first', searchMessage: resume },
  ] } }) });
  await f.open(); f.submit('tìm bãi ô tô gần Synthetic first'); await settle(); f.render(); await settle();
  assert.equal(f.nodes().filter(n => n.type === 'input' && n.props.type !== 'datetime-local').length, 1);
  f.button('Không phải — nhập địa điểm khác').props.onClick(); f.submit('Synthetic second'); f.render(); await settle();
  assert.equal(f.placeQueries.at(-1), 'Synthetic second');
  assert.equal(f.requests.length, 1);
  const chip = f.button('Chọn Synthetic place — Synthetic address');
  assert.match(chip.props.className, /min-h-11 w-full/, 'Dropdown choices remain full-width accessible tap targets');
  chip.props.onClick(); await settle();
  assert.equal(f.requests[1].message, resume);
  assert.equal(f.requests[1].origin.source, 'manual');
  assert.doesNotMatch(f.requests[1].message, /Synthetic/);
});

test('leave place search aborts lookup and allows an FAQ instead of geocoding it', async () => {
  let resolveLookup, signal;
  const f = fixture({ placeSearch: (_query, options) => { signal = options.signal; return new Promise(resolve => { resolveLookup = resolve; }); } });
  await f.open(); f.submit('tìm bãi ô tô'); await settle(); f.render();
  f.submit('Synthetic place'); f.render(); await settle();
  f.button('Hỏi câu khác').props.onClick(); f.render();
  assert.equal(signal.aborted, true);
  resolveLookup([{ id: 'late', name: 'Late place', address: 'Synthetic address', origin: { latitude: 11, longitude: 106, source: 'manual' } }]); await settle();
  assert.equal(f.button('Chọn Late place — Synthetic address'), undefined);
  f.submit('SmartPark là gì?'); await settle();
  assert.deepEqual(f.placeQueries, ['Synthetic place']);
  assert.equal(f.requests.length, 2);
  assert.equal(f.requests[1].message, 'SmartPark là gì?');
});

test('overlong place stays local with guidance and no geocoder or Assistant request', async () => {
  const f = fixture(); await f.open(); f.submit('tìm bãi ô tô'); await settle(); f.render(); f.submit('S'.repeat(101)); f.render(); await settle();
  assert.match(f.text(), /tối đa 100 ký tự/);
  assert.equal(f.requests.length, 1); assert.equal(f.placeQueries.length, 0);
});

for (const choice of ['replace', 'cancel']) test(`pending GPS cannot override ${choice} place intent`, async () => {
  let success, failure, lookupSignal;
  const f = fixture({ geolocation: { getCurrentPosition(ok, fail) { success = ok; failure = fail; } },
    actions: [{ type: 'origin_place_query', query: 'Synthetic first', searchMessage: 'tìm bãi ô tô radius=2' }],
    placeSearch: async (_query, options) => { lookupSignal = options.signal; return [{ id: 'synthetic', name: 'Synthetic place', address: 'Synthetic address', origin: { latitude: 11.234567, longitude: 106.765432, source: 'manual' } }]; },
  });
  await f.open(); f.submit('tìm bãi ô tô gần Synthetic first'); await settle(); f.render(); await settle();
  f.button('Dùng vị trí hiện tại').props.onClick();
  if (choice === 'replace') {
    f.button('Không phải — nhập địa điểm khác').props.onClick(); f.submit('Synthetic replacement'); f.render(); await settle();
  } else { f.button('Hỏi câu khác').props.onClick(); f.render(); }
  success({ coords: { latitude: 12, longitude: 107 } }); failure({ code: 1 });
  assert.equal(f.requests.length, 1, 'Stale GPS must not auto-resume a superseded search');
  if (choice === 'replace') {
    assert.equal(lookupSignal.aborted, false, 'Stale GPS must not cancel the replacement geocoder');
    f.button('Chọn Synthetic place — Synthetic address').props.onClick(); await settle();
    assert.equal(f.requests[1].origin.source, 'manual');
    assert.equal(f.requests[1].message, 'tìm bãi ô tô radius=2');
  } else {
    f.submit('SmartPark là gì?'); await settle(); assert.equal(f.requests[1].origin, undefined);
  }
});

test('mini place menu starts with three choices, expands on request, and Escape only closes that menu', async () => {
  const f = fixture({ actions: [{ type: 'origin_place_query', query: 'Synthetic', searchMessage: 'tìm bãi ô tô' }],
    placeSearch: async () => Array.from({ length: 5 }, (_, i) => ({ id: String(i), name: `Synthetic ${i}`, address: `Synthetic address ${i}`, origin: { latitude: 11, longitude: 106, source: 'manual' } })),
  });
  await f.open(); f.submit('tìm bãi ô tô gần Synthetic'); await settle(); f.render(); await settle();
  const choices = () => f.nodes().filter(n => n.type === 'button' && n.props['aria-label']?.startsWith('Chọn Synthetic'));
  assert.equal(choices().length, 3);
  f.button('Xem thêm (2)').props.onClick(); assert.equal(choices().length, 5);
  f.button('Thu gọn').props.onClick(); assert.equal(choices().length, 3);
  let stopped = false;
  f.nodes().find(n => n.props['aria-label'] === 'Gợi ý địa điểm').props.onKeyDown({ key: 'Escape', stopPropagation() { stopped = true; } });
  assert.equal(stopped, true); assert.equal(choices().length, 0);
  assert.equal(f.button('Mở danh sách địa điểm').props['aria-expanded'], false);
  assert.ok(f.nodes().find(n => n.props['aria-label'] === 'Câu hỏi'));
});

test('selected location is a client-only chat bubble, outside the toolbar and never in the next provider-bound question', async () => {
  const f = fixture(); await f.open(); f.submit('tìm bãi ô tô'); await settle(); f.render();
  f.submit('Synthetic place'); f.render(); await settle(); f.button('Chọn Synthetic place — Synthetic address').props.onClick();
  const bubble = f.nodes().find(n => n.props['aria-label'] === 'Thông báo vị trí');
  assert.ok(bubble); assert.match(f.text(), /Đang tìm quanh: Synthetic place/);
  await settle(); assert.equal(f.requests.length, 2);
  f.submit('SmartPark là gì?'); await settle();
  assert.equal(f.requests[2].message, 'SmartPark là gì?');
  assert.doesNotMatch(JSON.stringify(f.requests[2].message), /Synthetic/);
});

test('idle chat has only its composer and no location/language/draft tools; choices appear only after a search needs origin', async () => {
  const f = fixture(); await f.open();
  assert.equal(f.nodes().filter(n => n.type === 'input').length, 1);
  for (const name of ['Dùng vị trí hiện tại', 'Nhập địa điểm', 'Mở danh sách địa điểm', 'Tạo bản nháp']) assert.equal(f.button(name), undefined);
  assert.equal(f.nodes().some(n => n.type === 'select'), false);
  f.submit('SmartPark là gì?'); await settle(); assert.equal(f.button('Dùng vị trí hiện tại'), undefined);
  f.submit('tìm bãi ô tô'); await settle(); f.render();
  assert.ok(f.button('Dùng vị trí hiện tại')); assert.ok(f.button('Nhập địa điểm'));
});

test('a natural current-location follow-up uses GPS without sending that follow-up to Assistant', async () => {
  let success;
  const f = fixture({ geolocation: { getCurrentPosition(ok) { success = ok; } } });
  await f.open(); f.submit('tìm bãi ô tô'); await settle(); f.render();
  f.submit('dựa vào vị trí của tôi'); f.render();
  assert.equal(f.requests.length, 1); assert.equal(typeof success, 'function');
  success({ coords: { latitude: 11.234567, longitude: 106.765432 } }); await settle();
  assert.equal(f.requests[1].message, 'tìm bãi ô tô'); assert.equal(f.requests[1].origin.source, 'gps');
});

test('typing a replacement place directly invalidates an earlier GPS callback without requiring an extra button', async () => {
  let success;
  const f = fixture({ geolocation: { getCurrentPosition(ok) { success = ok; } } });
  await f.open(); f.submit('tìm bãi ô tô gần tôi'); await settle(); f.render();
  f.submit('Synthetic replacement'); f.render(); await settle();
  success({ coords: { latitude: 12, longitude: 107 } });
  assert.equal(f.requests.length, 1);
  f.button('Chọn Synthetic place — Synthetic address').props.onClick(); await settle();
  assert.equal(f.requests[1].origin.source, 'manual');
});

test('a missing vehicle produces contextual choices and the choice resumes the same search', async () => {
  let calls = 0;
  const f = fixture({ send: async () => ({ state: 'completed', answer: calls++ === 0 ? { outcome: 'clarification', actions: [
    { type: 'parking_vehicle_query', searchMessage: 'tìm bãi gần tôi radius=2' },
  ] } : { outcome: 'empty', actions: [] } }) });
  await f.open(); assert.equal(f.button('Ô tô'), undefined);
  f.submit('tìm bãi gần tôi radius=2'); await settle(); f.render();
  assert.ok(f.button('Ô tô')); assert.ok(f.button('Xe máy'));
  assert.equal(f.button('Dùng vị trí hiện tại'), undefined, 'Vehicle is clarified before asking for origin');
  f.button('Ô tô').props.onClick(); await settle();
  assert.equal(f.requests[1].message, 'tìm bãi ô tô gần tôi radius=2');
  assert.equal(f.button('Ô tô'), undefined);
});

test('loading a different conversation clears the old place query and continuation', async () => {
  const f = fixture({ actions: [{ type: 'origin_place_query', query: 'Synthetic old place', searchMessage: 'tìm bãi ô tô radius=2' }] });
  await f.open(); f.submit('tìm bãi ô tô gần Synthetic old place'); await settle(); f.render(); await settle();
  assert.ok(f.button('Chọn Synthetic place — Synthetic address'));
  f.replaceConversation(); f.button('Lịch sử').props.onClick(); await settle(); f.render();
  f.button('Mở Chat 2').props.onClick(); await settle(); f.render();
  assert.equal(f.button('Chọn Synthetic place — Synthetic address'), undefined);
  assert.equal(f.button('Dùng vị trí hiện tại'), undefined);
  assert.equal(f.requests.length, 1, 'Loading another chat must not resume the previous chat search');
});
