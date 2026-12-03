const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const test = require('node:test');
const { createRequire } = require('node:module');
const feRequire = createRequire(path.join(__dirname, '../../FE/package.json'));
const ts = feRequire('typescript');
const uuid = '11111111-1111-4111-8111-111111111111';
const vehicleId = '22222222-2222-4222-8222-222222222222';
const baseTime = Date.parse('2032-02-28T00:00:00Z');
const startAt = '2032-02-29T08:00:00+07:00', endAt = '2032-02-29T10:00:00+07:00';
function compile(file, imports = {}, extra = {}) {
  const context = { exports: {}, require: name => {
    if (name in imports) return imports[name];
    throw Error('Unexpected dependency: ' + name);
  }, ...extra };
  vm.runInNewContext(ts.transpileModule(fs.readFileSync(path.join(__dirname, '../../FE/src', file), 'utf8'), {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, jsx: ts.JsxEmit.ReactJSX },
  }).outputText, context);
  return context.exports;
}
const helpers = compile('lib/assistantBookingPreview.ts');
const site = { siteId: uuid, name: 'Synthetic CAR site', vehicleType: 'CAR', startAt, endAt };

test('B03 payload lifetime is exactly 15 minutes; metadata/labels never enter the entry payload', () => {
  const draft = helpers.createAssistantBookingDraft(site, 4, baseTime);
  assert.equal(helpers.assistantBookingPayload(draft, 4, baseTime + 899999).siteId, uuid);
  for (const [generation, now] of [[4, baseTime + 900000], [4, baseTime - 1], [5, baseTime]])
    assert.equal(helpers.assistantBookingPayload(draft, generation, now), null);
  const payload = helpers.assistantBookingPayload({ ...draft, vehicleId, vehicleLabel: 'Synthetic vehicle' }, 4, baseTime);
  assert.deepEqual(JSON.parse(JSON.stringify(payload)), { siteId: uuid, vehicleType: 'CAR', vehicleId, startAt, endAt });
  assert.equal(draft.createdAt, baseTime);
});

test('B04 only explicit CAR owner IDs are selectable; text/plates never resolve an ID', () => {
  for (const raw of [{ vehicleType: 'CAR', displayLabel: '51A-000.01' },
    { id: vehicleId, vehicleType: 'MOTORCYCLE', displayLabel: 'Synthetic bike' },
    { id: 'Synthetic vehicle', vehicleType: 'CAR', displayLabel: 'Synthetic' }])
    assert.equal(helpers.assistantVehicleChoice(raw), null);
  assert.equal(helpers.assistantVehicleChoice({ Id: vehicleId, VehicleType: 'CAR', DisplayLabel: 'Synthetic car' }).id, vehicleId);
  const draft = helpers.createAssistantBookingDraft(site, 1, baseTime);
  for (const delta of [{ startAt: '2032-02-29T08:00:00' }, { endAt: startAt },
    { startAt: '2032-02-30T08:00:00+07:00' }, { startAt: '2032-02-29T24:00:00+07:00' },
    { startAt: '2000-01-01T00:00:00+07:00' }, { vehicleId: 'plate 51A-000.01' }, { vehicleType: 'MOTORCYCLE' }])
    assert.equal(helpers.assistantBookingPayload({ ...draft, ...delta }, 1, baseTime), null);
});

test('B04 UTC search times convert to +07:00 without shifting the instant or losing seconds', () => {
  const original = '2032-02-29T01:00:12.123Z';
  const draft = helpers.createAssistantBookingDraft({ ...site, startAt: original }, 1, baseTime);
  assert.equal(draft.startAt, '2032-02-29T08:00:12.123+07:00');
  assert.equal(Date.parse(draft.startAt), Date.parse(original));
});

// Reuse the existing node:test hook/JSX fixture approach; no browser packages.
async function fixture({ callback, onOpenBooking, category = 'CAR' } = {}) {
  let slots = [], effects = [], cursor = 0, tree, generation = 1, now = baseTime;
  const requests = [], events = [], sent = [], listeners = new Map();
  let focusCount = 0;
  const settle = () => new Promise(resolve => setImmediate(resolve));
  class Clock extends Date { constructor(...args) { super(...(args.length ? args : [now])); } static now() { return now; } }
  const booking = compile('lib/assistantBookingPreview.ts', {}, { Date: Clock });
  const react = {
    useState(initial) { const index = cursor++; if (!(index in slots)) slots[index] = typeof initial === 'function' ? initial() : initial;
      return [slots[index], value => { slots[index] = typeof value === 'function' ? value(slots[index]) : value; }]; },
    useRef(initial) { const index = cursor++; return slots[index] ??= { current: initial }; },
    useId() { cursor++; return 'synthetic-title'; }, useSyncExternalStore() { cursor++; return generation; },
    useEffect(effect, deps) { const index = cursor++, previous = slots[index];
      if (!previous || deps.some((d, i) => d !== previous.deps[i])) effects.push(() => { previous?.cleanup?.(); slots[index] = { deps, cleanup: effect() }; }); },
  };
  react.useLayoutEffect = react.useEffect;
  // Model component identity at each hook position: state survives rerenders,
  // and only a changed React type/key unmounts that component's hooks.
  const identities = new Map();
  const jsx = (type, props, key) => {
    if (typeof type !== 'function') {
      if (type === 'button' && props?.ref) props.ref.current = { focus() { focusCount++; } };
      return { type, props, key };
    }
    const position = cursor, previous = identities.get(position);
    if (previous && (previous.type !== type || previous.key !== key)) {
      slots.slice(position).forEach(slot => slot?.cleanup?.());
      slots.length = position;
      for (const index of identities.keys()) if (index >= position) identities.delete(index);
    }
    identities.set(position, { type, key });
    return type(props);
  };
  const cards = [
    { type: 'parking', vehicleType: category, startAt, endAt, parking: { siteId: uuid, name: site.name, address: 'Synthetic address',
      availability: { kind: 'interval', availableCount: 2 }, fieldStatus: {} } },
    { type: 'vehicles', items: [{ id: vehicleId, vehicleType: 'CAR', displayLabel: 'Synthetic car' },
      { id: '33333333-3333-4333-8333-333333333333', vehicleType: 'MOTORCYCLE', displayLabel: 'Synthetic bike' }] },
  ];
  const conversation = { id: uuid, revision: 0, locale: 'vi' };
  const assistantApi = new Proxy({
    capabilities: async () => ({ enabled: true }), conversations: async () => ({ items: [conversation] }),
    history: async () => ({ conversation, items: [{ id: uuid, role: 'assistant', content: 'Synthetic results', cards, actions: [], sources: [] }], nextCursor: null }),
    send: async (...args) => { requests.push(args); return { state: 'completed' }; },
  }, { get(target, name) { if (!(name in target)) throw Error('Unexpected Assistant operation: ' + String(name)); return target[name]; } });
  const component = compile('components/chat/DriverChatbot.tsx', {
    './AssistantHistoryPanel': { AssistantHistoryPanel: 'history-panel' },
    './AssistantLocationPicker': { AssistantLocationPicker: 'location-picker' },
    '../../lib/assistantPlaceSearch': { assistantPlaceAction: () => null },
    react, 'react/jsx-runtime': { jsx, jsxs: jsx },
    '../../lib/assistantApi': { assistantApi, assistantConfigured: true },
    '../../lib/assistantParkingCard': compile('lib/assistantParkingCard.ts'), '../../lib/assistantBookingPreview': booking,
    '../../lib/authApi': { AuthApiError: class extends Error {}, getAuthSessionGeneration: () => generation, subscribeAuthSession() {} },
    '../icon/UntitledIcon': { UntitledIcon: 'icon' },
  }, { Date: Clock, AbortController, crypto: { randomUUID: () => uuid }, navigator: {},
    document: { hidden: false, addEventListener(type, fn) { if (type === 'keydown') listeners.set(type, fn); },
      removeEventListener(type, fn) { if (listeners.get(type) === fn) listeners.delete(type); } },
    window: { setTimeout: () => 1, clearTimeout() {}, setInterval: () => 1, clearInterval() {}, addEventListener() {}, removeEventListener() {}, dispatchEvent: event => events.push(event.detail),
      history: { pushState: () => assert.fail('No URL persistence') } },
    CustomEvent: class { constructor(type, options) { this.type = type; this.detail = options.detail; assert.equal(type, 'sp:dashboard-nav'); } },
    localStorage: { setItem() { assert.fail('No persistence'); } },
  });
  const render = () => { cursor = 0; tree = component.DriverChatbot(callback ? {
    openBookingEntry: async intent => { sent.push(JSON.parse(JSON.stringify(intent))); return callback(intent); },
  } : onOpenBooking ? {
    onOpenBooking: async intent => { sent.push(JSON.parse(JSON.stringify(intent))); return onOpenBooking(intent); },
  } : {}); effects.splice(0).forEach(effect => effect()); return tree; };
  const nodes = (node, out = []) => { if (Array.isArray(node)) node.forEach(n => nodes(n, out));
    else if (node && typeof node === 'object') { out.push(node); nodes(node.props?.children, out); } return out; };
  const text = node => Array.isArray(node) ? node.map(text).join(' ') : node && typeof node === 'object' ? text(node.props?.children) : typeof node === 'string' || typeof node === 'number' ? String(node) : '';
  const button = label => nodes(render()).find(n => n.type === 'button' && (n.props['aria-label'] === label || text(n).replace(/\s+/g, ' ').trim() === label));
  const click = async name => { const node = button(name); assert.ok(node, 'Missing button: ' + name);
    if (!node.props.disabled) node.props.onClick(); render(); await settle(); render(); };
  render(); await settle(); await click('Trợ lý · Lịch sử'); await click('Chọn bãi');
  return { button, click, sent, events, requests, text: () => text(render()), advance: ms => { now += ms; }, render,
    escape() { let prevented = false; listeners.get('keydown')?.({ key: 'Escape', preventDefault() { prevented = true; } }); render(); return prevented; },
    focused: () => focusCount,
    edit: async (label, value) => { nodes(render()).find(n => n.type === 'input' && n.props['aria-label'] === label).props.onChange({ target: { value } }); render(); await settle(); },
    switchAccount: async () => { generation++; render(); await settle(); render(); },
    async submit(value) {
      nodes(render()).find(n => n.type === 'input' && n.props['aria-label'] === 'Câu hỏi').props.onChange({ target: { value } });
      nodes(render()).find(n => n.type === 'form' && !n.props.method).props.onSubmit({ preventDefault() {} });
      render(); await settle(); render();
    },
    async dispose() { slots.forEach(s => s?.cleanup?.()); },
  };
}

test('U02 Escape closes driver chat, restores launcher focus and does not send or lose the draft', async () => {
  const f = await fixture();
  try {
    assert.equal(f.focused(), 0, 'Mount must not steal focus');
    assert.ok(f.button('Đóng'));
    assert.equal(f.escape(), true);
    assert.ok(f.button('Trợ lý · Lịch sử'));
    assert.equal(f.button('Đóng'), undefined);
    assert.equal(f.focused(), 1);
    assert.deepEqual(f.requests, []);
    await f.click('Trợ lý · Lịch sử');
    assert.match(f.text(), /Synthetic CAR site/);
  } finally { await f.dispose(); }
});

test('C-lite uses only find navigation, retains site/time review and makes no booking claim', async () => {
  const f = await fixture();
  try {
    assert.equal(f.button('Mở form đặt chỗ'), undefined);
    await f.click('Đi tới màn hình tìm bãi');
    assert.deepEqual(f.events, ['find']); assert.deepEqual(f.requests, []);
    assert.match(f.text(), /Synthetic CAR site/); assert.match(f.text(), /29\/2\/2032/);
    assert.match(f.text(), /Chưa có điền sẵn/);
  } finally { await f.dispose(); }
});

test('B01/B06 callback mock receives only explicitly selected CAR IDs and times, without Assistant mutations', async () => {
  const f = await fixture({ callback: async () => ({ status: 'opened', warnings: { vehicleId: 'invalid' } }) });
  try {
    assert.equal(f.sent.length, 0);
    assert.equal(f.button('Chọn xe Synthetic bike'), undefined);
    await f.click('Chọn xe Synthetic car'); await f.click('Mở form đặt chỗ');
    assert.deepEqual(f.sent, [{ siteId: uuid, vehicleType: 'CAR', vehicleId, startAt, endAt }]);
    assert.deepEqual(f.requests, []); assert.match(f.text(), /Chưa tạo đặt chỗ/);
    assert.match(f.text(), /chọn hoặc nhập lại trường tương ứng/);
  } finally { await f.dispose(); }
});

test('Booking FE void callback receives the reviewed intent and uses neutral handoff guidance', async () => {
  const f = await fixture({ onOpenBooking: async () => undefined });
  try {
    await f.click('Chọn xe Synthetic car');
    await f.click('Mở form đặt chỗ');
    assert.deepEqual(f.sent, [{ siteId: uuid, vehicleType: 'CAR', vehicleId, startAt, endAt }]);
    assert.match(f.text(), /Yêu cầu đã được chuyển tới màn hình đặt chỗ/);
    assert.match(f.text(), /xem kết quả hoặc cảnh báo/);
    assert.match(f.text(), /Chat chưa tạo đặt chỗ/);
    assert.doesNotMatch(f.text(), /Chưa xác nhận được form đã mở|Đã mở form đặt chỗ|Không tìm thấy bãi|Chưa đọc được bãi/);
    assert.deepEqual(f.requests, []);
  } finally { await f.dispose(); }
});

test('Booking FE callback rejection remains retryable without disclosing its exception', async () => {
  const f = await fixture({ onOpenBooking: async () => { throw Error('synthetic-private-credential'); } });
  try {
    await f.click('Mở form đặt chỗ');
    assert.match(f.text(), /Chưa đọc được bãi đã chọn/);
    assert.doesNotMatch(f.text(), /synthetic-private-credential|Yêu cầu đã được chuyển/);
    await f.click('Mở form đặt chỗ');
    assert.deepEqual(f.sent[1], f.sent[0]);
    assert.deepEqual(f.requests, []);
  } finally { await f.dispose(); }
});

test('B03 rendering, reopening and retry never renew draft; exact expiry requires a new site review', async () => {
  const f = await fixture({ callback: async () => 'site_lookup_failed' });
  try {
    await f.click('Mở form đặt chỗ'); f.advance(899999); await f.render();
    await f.click('Mở form đặt chỗ'); assert.equal(f.sent.length, 2);
    f.advance(1); await f.click('Mở form đặt chỗ');
    assert.equal(f.sent.length, 2); assert.match(f.text(), /hết hạn/);
    await f.click('Đóng'); await f.click('Trợ lý · Lịch sử');
    await f.click('Mở form đặt chỗ'); assert.equal(f.sent.length, 2);
    await f.click('Chọn bãi'); await f.click('Mở form đặt chỗ'); assert.equal(f.sent.length, 3);
  } finally { await f.dispose(); }
});

test('B02 account change clears draft and selected vehicle; never auto opens', async () => {
  const f = await fixture({ callback: async () => 'opened' });
  try {
    await f.click('Chọn xe Synthetic car'); await f.switchAccount();
    assert.equal(f.button('Mở form đặt chỗ'), undefined); assert.equal(f.sent.length, 0);
    await f.click('Trợ lý · Lịch sử'); await f.click('Chọn bãi'); await f.click('Mở form đặt chỗ');
    assert.equal(f.sent[0].vehicleId, undefined);
  } finally { await f.dispose(); }
});

test('B04 editing invalid hours blocks entry, clearing fields leaves selection to the form', async () => {
  const f = await fixture({ callback: async () => 'opened' });
  try {
    await f.edit('Giờ đi bản nháp', '2032-02-29T07:00');
    await f.click('Mở form đặt chỗ'); assert.equal(f.sent.length, 0); assert.match(f.text(), /khung giờ chưa hợp lệ/);
    await f.edit('Giờ đến bản nháp', ''); await f.edit('Giờ đi bản nháp', ''); await f.click('Mở form đặt chỗ');
    assert.deepEqual(f.sent, [{ siteId: uuid, vehicleType: 'CAR' }]);
  } finally { await f.dispose(); }
});

test('B04 callback exception is retryable but never renews expiry or renders exception content', async () => {
  const f = await fixture({ callback: async () => { throw Error('synthetic-private-credential'); } });
  try {
    await f.click('Mở form đặt chỗ'); assert.match(f.text(), /thử lại khi nháp còn hạn/);
    assert.doesNotMatch(f.text(), /synthetic-private-credential/);
    f.advance(900000); await f.click('Mở form đặt chỗ'); assert.equal(f.sent.length, 1);
  } finally { await f.dispose(); }
});

for (const [status, message] of [['site_not_found', /Không tìm thấy/], ['site_unavailable', /chưa có dữ liệu ô tô/],
  ['site_lookup_failed', /thử lại khi nháp còn hạn/], ['unsupported_vehicle_type', /chỉ hỗ trợ ô tô/],
  ['auth_required', /đăng nhập Driver/]]) test(`B04 callback ${status} preserves the chosen intent`, async () => {
  const f = await fixture({ callback: async () => status });
  try {
    await f.click('Mở form đặt chỗ'); assert.match(f.text(), message);
    await f.click('Mở form đặt chỗ'); assert.deepEqual(f.sent[1], f.sent[0]);
    assert.deepEqual(f.requests, []);
  } finally { await f.dispose(); }
});

test('B02/B06 double click is bounded and a late callback after account switch cannot report success', async () => {
  let resolve;
  const f = await fixture({ callback: () => new Promise(done => { resolve = done; }) });
  try {
    const button = f.button('Mở form đặt chỗ');
    button.props.onClick(); button.props.onClick(); assert.equal(f.sent.length, 1);
    await f.switchAccount(); resolve('opened'); await new Promise(done => setImmediate(done));
    assert.doesNotMatch(f.text(), /Đã mở form đặt chỗ/); assert.equal(f.sent.length, 1);
  } finally { await f.dispose(); }
});

test('S12 motorcycle remains view-only with no booking or C-lite CTA', async () => {
  const f = await fixture({ category: 'MOTORCYCLE', callback: async () => assert.fail('No motorcycle entry') });
  try {
    assert.equal(f.button('Mở form đặt chỗ'), undefined); assert.equal(f.button('Đi tới màn hình tìm bãi'), undefined);
    assert.match(f.text(), /chỉ tìm và xem thông tin/); assert.deepEqual(f.requests, []);
  } finally { await f.dispose(); }
});

test('B06 đặt luôn/hủy/thanh toán/thêm xe only guide, never send a provider message or mutation', async () => {
  const f = await fixture({ callback: async () => assert.fail('No automatic booking') });
  try {
    for (const text of ['đặt luôn', 'Đặt luôn', 'ĐẶT LUÔN', 'hủy', 'HỦY', 'thanh toán', 'THANH TOÁN', 'thêm xe', 'THÊM XE']) await f.submit(text);
    assert.deepEqual(f.requests, []); assert.deepEqual(f.sent, []); assert.match(f.text(), /Xe của tôi/);
  } finally { await f.dispose(); }
});
