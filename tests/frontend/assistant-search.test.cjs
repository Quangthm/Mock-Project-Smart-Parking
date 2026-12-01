const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const test = require('node:test');
const ts = require('../../FE/node_modules/typescript');
const root = path.join(__dirname, '../../FE/src');
const compile = file => ts.transpileModule(fs.readFileSync(path.join(root, file), 'utf8'), {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, jsx: ts.JsxEmit.ReactJSX },
}).outputText;
const cardExports = {};
vm.runInThisContext(`(function(exports) {${compile('lib/assistantParkingCard.ts')}\n})`)(cardExports);
const bookingExports = {};
vm.runInThisContext(`(function(exports) {${compile('lib/assistantBookingPreview.ts')}\n})`)(bookingExports);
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

test('S15 tariff/hour, estimate/total and genuine zero retain meaning; stale/missing are never zero', () => {
  const price = (kind, amountVnd, billingUnit) => ({ kind, amountVnd, billingUnit });
  assert.match(cardExports.assistantParkingCard(card('current', 3, 'fresh', price('tariff', 0, 'hour'), 'fresh')).pricing, /0 ₫\/giờ/);
  assert.match(cardExports.assistantParkingCard(card('interval', 3, 'fresh', price('estimate', 20000, 'total'), 'fresh')).pricing, /Ước tính tổng.*chưa phải báo giá/);
  assert.doesNotMatch(cardExports.assistantParkingCard(card('current', null, 'stale', null, 'stale')).pricing, /0/);
  assert.equal(cardExports.assistantParkingCard(card('interval')).selection.startAt, '2032-02-29T08:00:00+07:00');
});

function fixture({ geolocation, cards = [], send } = {}) {
  const slots = [], effects = [], requests = [];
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
  const conversation = { id: uuid, revision: 0, locale: 'vi' };
  const history = () => ({ items: cards.length ? [{ id: uuid, role: 'assistant', content: 'Synthetic results', cards, actions: [], sources: [] }] : [],
    conversation, nextCursor: null, activeRequestClientMessageId: null });
  const api = {
    capabilities: async () => ({ enabled: true }), conversations: async () => ({ items: [conversation] }), history: async () => history(),
    create: async () => conversation,
    send: async (_id, body) => { requests.push(JSON.parse(JSON.stringify(body))); return send ? send(body) : { state: 'completed' }; },
    result: async () => { const e = new AuthApiError(); e.status = 404; throw e; },
  };
  class AuthApiError extends Error {}
  const jsx = (type, props) => typeof type === 'function' ? type(props) : ({ type, props });
  const context = { exports: {}, Error, Number, navigator: { geolocation }, AbortController,
    crypto: { randomUUID: () => uuid },
    localStorage: { setItem: () => assert.fail('must not persist coordinates') },
    document: { hidden: false, addEventListener() {}, removeEventListener() {} },
    window: { setInterval: () => 1, clearInterval() {}, addEventListener() {}, removeEventListener() {},
      history: { pushState: () => assert.fail('must not put coordinates in URL') } },
    require(name) {
      if (name === 'react') return react;
      if (name === 'react/jsx-runtime') return { jsx, jsxs: jsx };
      if (name === '../../lib/assistantApi') return { assistantApi: api, assistantConfigured: true };
      if (name === '../../lib/assistantParkingCard') return cardExports;
      if (name === '../../lib/authApi') return { AuthApiError, getAuthSessionGeneration: () => generation, subscribeAuthSession() {} };
      if (name === '../../lib/assistantBookingPreview') return bookingExports;
      if (name === '../icon/UntitledIcon') return { UntitledIcon: 'icon' };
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
  const submit = value => { change('Câu hỏi', value); nodes(render()).find(n => n.type === 'form' && !n.props.method).props.onSubmit({ preventDefault() {} }); };
  async function open() { render(); await settle(); button('Trợ lý · Lịch sử').props.onClick(); render(); await settle(); render(); }
  return { open, button, change, submit, requests, text: () => text(render()), nodes: () => nodes(render()), render, switchAccount: () => { generation++; }, unmount: () => slots.forEach(s => s?.cleanup?.()), get writes() { return writes; } };
}

test('S02 GPS sends structured origin and never appends location to the message', async () => {
  let success, options;
  const f = fixture({ geolocation: { getCurrentPosition(ok, _fail, settings) { success = ok; options = settings; } } });
  await f.open(); f.button('Dùng vị trí hiện tại').props.onClick();
  assert.equal(options.timeout, 10000); assert.equal(options.maximumAge, 0);
  success({ coords: { latitude: 10.123456, longitude: 105.654321 } });
  f.submit('tìm bãi ô tô gần tôi'); await settle();
  assert.deepEqual(f.requests[0].origin, { latitude: 10.123456, longitude: 105.654321, source: 'gps' });
  assert.equal(f.requests[0].message, 'tìm bãi ô tô gần tôi');
});

for (const [code, expected] of [[1, /từ chối/], [2, /Không lấy được/], [3, /hết giờ/]]) test(`S02 GPS error ${code} offers a manual choice`, async () => {
  const f = fixture({ geolocation: { getCurrentPosition(_ok, fail) { fail({ code }); } } });
  await f.open(); f.button('Dùng vị trí hiện tại').props.onClick(); assert.match(f.text(), expected);
  f.submit('tìm bãi ô tô gần tôi'); await settle(); assert.equal(f.requests[0].origin, undefined);
});

test('S02 unsupported browser does not invent an origin', async () => {
  const f = fixture(); await f.open(); f.button('Dùng vị trí hiện tại').props.onClick();
  assert.match(f.text(), /không hỗ trợ/);
});

test('S04 manual choice wins over late GPS success and error', async () => {
  let success, failure;
  const f = fixture({ geolocation: { getCurrentPosition(ok, fail) { success = ok; failure = fail; } } });
  await f.open(); f.button('Dùng vị trí hiện tại').props.onClick();
  f.change('Vĩ độ', '11.234567'); f.change('Kinh độ', '106.765432'); f.button('Dùng vị trí đã chọn').props.onClick();
  success({ coords: { latitude: 10, longitude: 105 } }); failure({ code: 1 });
  assert.match(f.text(), /Đã chọn vị trí thủ công/);
  f.submit('tìm bãi ô tô'); await settle();
  assert.deepEqual(f.requests[0].origin, { latitude: 11.234567, longitude: 106.765432, source: 'manual' });
});

test('GPS callbacks after logout/unmount cannot write state', async () => {
  let success;
  const f = fixture({ geolocation: { getCurrentPosition(ok) { success = ok; } } });
  await f.open(); f.button('Dùng vị trí hiện tại').props.onClick(); f.switchAccount(); f.unmount(); const before = f.writes;
  success({ coords: { latitude: 10, longitude: 105 } }); assert.equal(f.writes, before);
});

test('retry preserves original origin and client message identity', async () => {
  const f = fixture({ send: async () => { throw Error('lost response'); } }); await f.open();
  f.change('Vĩ độ', '10.123456'); f.change('Kinh độ', '105.654321'); f.button('Dùng vị trí đã chọn').props.onClick();
  f.submit('tìm bãi ô tô'); await settle();
  f.button('Kiểm tra kết quả').props.onClick(); await settle();
  f.button('Gửi lại cùng mã').props.onClick(); await settle();
  assert.deepEqual(f.requests[1], f.requests[0]);
});

test('choosing a real site card stores selection without calling a mutation or sending another message', async () => {
  const f = fixture({ cards: [card('interval')] }); await f.open();
  f.button('Chọn bãi').props.onClick(); assert.match(f.text(), /Đã chọn\s+Synthetic site/); assert.equal(f.requests.length, 0);
  assert.ok(f.nodes().some(n => n.props['aria-label'] === 'Bãi đã chọn'));
  f.button('Bỏ chọn bãi').props.onClick(); assert.doesNotMatch(f.text(), /Đã chọn\s+Synthetic site/);
});
