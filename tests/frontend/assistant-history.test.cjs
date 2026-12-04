const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const test = require('node:test');
const ts = require('../../FE/node_modules/typescript');
const settle = () => new Promise(resolve => setImmediate(resolve));
const uuid = n => `10000000-0000-4000-8000-${String(n).padStart(12, '0')}`;
function fixture({ enabled = true, deletedOnly = false } = {}) {
  const slots = [], effects = [], calls = [], rows = [];
  let cursor = 0, tree, generation = 1, number = 0, failCreate = false, failList = false, holdList;
  const react = {
    useState(initial) { const i = cursor++; if (!(i in slots)) slots[i] = typeof initial === 'function' ? initial() : initial;
      return [slots[i], value => { slots[i] = typeof value === 'function' ? value(slots[i]) : value; }]; },
    useRef(initial) { return slots[cursor++] ??= { current: initial }; },
    useId() { cursor++; return 'delete-title'; },
    useSyncExternalStore() { cursor++; return generation; },
    useEffect(effect, deps) { const i = cursor++, old = slots[i]; if (!old || deps.some((v, j) => v !== old.deps[j])) effects.push(() => {
      old?.cleanup?.(); slots[i] = { deps, cleanup: effect() };
    }); },
  };
  react.useLayoutEffect = react.useEffect;
  function add() { const n = ++number; const row = { id: uuid(n), title: `Chat ${n}`, locale: 'vi', revision: 2,
    createdAt: '2026-12-01T12:00:00Z', lastMessageAt: '2026-12-01T12:01:00Z', expiresAt: null, deletedAt: null };
    rows.push(row); return row; }
  add();
  if (deletedOnly) { rows[0].deletedAt = new Date().toISOString(); rows[0].expiresAt = new Date(Date.now() + 7 * 86400000).toISOString(); }
  const creations = new Map();
  const api = {
    capabilities: async () => ({ enabled }),
    conversations: async (after, signal) => {
      calls.push(['list', after]); if (failList) { failList = false; throw Error('synthetic list failure'); }
      if (holdList) await holdList;
      const live = rows.filter(row => !row.deletedAt).slice().reverse();
      const start = after ? Number(after) : 0;
      return { items: live.slice(start, start + 2), nextCursor: live.length > start + 2 ? String(start + 2) : null };
    },
    deletedConversations: async () => { calls.push(['trash']); return { items: rows.filter(row => row.deletedAt), nextCursor: null }; },
    history: async id => { calls.push(['history', id]); return { conversation: rows.find(row => row.id === id),
      items: [{ id: uuid(100), sequence: 2, role: 'assistant', content: `Transcript ${id}`, actions: [], sources: [], cards: [] }], nextCursor: null }; },
    create: async key => {
      calls.push(['create', key]); if (!creations.has(key)) creations.set(key, add());
      if (failCreate) { failCreate = false; throw Error('synthetic unknown outcome'); }
      return creations.get(key);
    },
    reset: async id => { calls.push(['delete', id]); const row = rows.find(row => row.id === id); row.deletedAt = new Date().toISOString(); row.expiresAt = new Date(Date.now() + 7 * 86400000).toISOString(); },
    restore: async id => { calls.push(['restore', id]); const row = rows.find(row => row.id === id); row.deletedAt = row.expiresAt = null; return row; },
    send: async () => { assert.fail('History must not send messages or mutate bookings'); },
  };
  const jsx = (type, props) => {
    if (type === 'dialog' && props.ref && !props.ref.current) props.ref.current = { open: false, returnValue: '', showModal() { this.open = true; } };
    return typeof type === 'function' ? type(props) : { type, props };
  };
  const context = { exports: {}, AbortController, crypto: { randomUUID: () => uuid(1000 + calls.length) },
    navigator: {}, document: { hidden: false, addEventListener() {}, removeEventListener() {} },
    window: { setInterval: () => 1, clearInterval() {}, setTimeout: () => 1, clearTimeout() {}, addEventListener() {}, removeEventListener() {} },
    localStorage: { setItem() { assert.fail('No persisted client transcript'); } },
    require(name) {
      if (name === 'react') return react;
      if (name === 'react/jsx-runtime') return { jsx, jsxs: jsx };
      if (name === '../../lib/assistantApi') return { assistantApi: api, assistantConfigured: true };
      if (name === '../../lib/authApi') return { AuthApiError: class extends Error {}, getAuthSessionGeneration: () => generation, subscribeAuthSession() {} };
      if (name === '../icon/UntitledIcon') return { UntitledIcon: 'icon' };
      if (name === './AssistantLocationPicker') return { AssistantLocationPicker: 'location-picker' };
      if (name === './AssistantHistoryPanel') return compile('components/chat/AssistantHistoryPanel.tsx');
      if (name.startsWith('../../lib/')) return compile('lib/' + name.split('/').at(-1) + '.ts');
      throw Error('Unexpected import ' + name);
    },
  };
  function compile(file) { const module = { ...context, exports: {} };
    vm.runInNewContext(ts.transpileModule(fs.readFileSync(path.join(__dirname, '../../FE/src', file), 'utf8').replace('import.meta.env.VITE_MAPTILER_API_KEY', '"synthetic-map-key"'),
      { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, jsx: ts.JsxEmit.ReactJSX } }).outputText, module); return module.exports; }
  const component = compile('components/chat/DriverChatbot.tsx');
  function render() { cursor = 0; tree = component.DriverChatbot({}); effects.splice(0).forEach(effect => effect()); return tree; }
  function nodes(node, out = []) { if (Array.isArray(node)) node.forEach(value => nodes(value, out));
    else if (node && typeof node === 'object') { out.push(node); nodes(node.props?.children, out); } return out; }
  function text(node) { return Array.isArray(node) ? node.map(text).join(' ') : node && typeof node === 'object' ? text(node.props?.children) : node == null || typeof node === 'boolean' ? '' : String(node); }
  const button = label => nodes(render()).find(n => n.type === 'button' && (n.props['aria-label'] === label || text(n) === label));
  async function click(label) { const b = button(label); assert.ok(b, `Missing ${label}`); assert.ok(!b.props.disabled, `Disabled ${label}`); b.props.onClick(); render(); await settle(); render(); }
  async function closeDialog(value) { const dialog = nodes(render()).find(n => n.type === 'dialog'); dialog.props.ref.current.open = false;
    dialog.props.onClose({ currentTarget: { returnValue: value } }); render(); await settle(); render(); }
  async function open() { render(); await settle(); await click('Trợ lý · Lịch sử'); }
  return { open, click, button, nodes: () => nodes(render()), calls, rows, add, closeDialog, text: () => text(render()),
    failCreate: () => { failCreate = true; }, failList: () => { failList = true; }, holdList: value => { holdList = value; },
    switchAccount: () => { generation++; }, render };
}

test('history replaces transcript/composer inside the widget; back restores one composer', async () => {
  const f = fixture(); await f.open();
  assert.equal(f.nodes().filter(n => n.type === 'input').length, 1);
  assert.equal(f.button('Mới'), undefined);
  await f.click('Lịch sử'); assert.ok(f.button('Mở Chat 1')); assert.ok(f.button('＋ Mới'));
  assert.equal(f.nodes().filter(n => n.type === 'input').length, 0);
  assert.match(f.text(), /Đang mở/);
  await f.click('‹ Quay lại'); assert.equal(f.nodes().filter(n => n.type === 'input').length, 1);
});

test('new creates a separate chat and keeps the old transcript; close preserves selected chat', async () => {
  const f = fixture(); await f.open(); await f.click('Lịch sử'); await f.click('＋ Mới');
  assert.equal(f.rows.length, 2); assert.equal(f.calls.filter(c => c[0] === 'delete').length, 0);
  await f.click('Lịch sử'); await f.click('Mở Chat 1');
  const before = f.calls.filter(c => c[0] === 'history').length;
  await f.click('Đóng'); await f.click('Trợ lý · Lịch sử');
  assert.equal(f.calls.filter(c => c[0] === 'history').length, before);
  assert.match(f.text(), new RegExp(`Transcript ${uuid(1)}`));
});

test('explicit delete confirmation removes only the chosen row; restore keeps other chats', async () => {
  const f = fixture(); f.add(); await f.open(); await f.click('Lịch sử');
  await f.click('Xóa Chat 1'); await f.closeDialog('keep'); assert.equal(f.calls.filter(c => c[0] === 'delete').length, 0);
  await f.click('Xóa Chat 1'); await f.closeDialog('reset');
  assert.ok(f.button('Mở Chat 2')); assert.equal(f.button('Mở Chat 1'), undefined);
  assert.deepEqual(f.calls.filter(c => c[0] === 'delete'), [['delete', uuid(1)]]);
  await f.click('Đã xóa gần đây'); assert.ok(f.button('Khôi phục Chat 1')); await f.click('Khôi phục Chat 1');
  await f.click('Về lịch sử chat'); assert.ok(f.button('Mở Chat 1')); assert.ok(f.button('Mở Chat 2'));
});

test('unknown create outcome retries the same creation key without deleting or duplicating chats', async () => {
  const f = fixture(); await f.open(); await f.click('Lịch sử'); f.failCreate(); await f.click('＋ Mới');
  assert.match(f.text(), /Chat cũ vẫn được giữ/); await f.click('＋ Mới');
  const creates = f.calls.filter(c => c[0] === 'create'); assert.equal(creates.length, 2); assert.equal(creates[0][1], creates[1][1]);
  assert.equal(f.rows.length, 2); assert.equal(f.calls.filter(c => c[0] === 'delete').length, 0);
});

test('list failure has explicit retry and pagination appends remaining chats', async () => {
  const f = fixture(); f.add(); f.add(); await f.open(); f.failList(); await f.click('Lịch sử');
  assert.match(f.text(), /Không tải được lịch sử/); await f.click('Tải lại danh sách');
  assert.equal(f.button('Mở Chat 1'), undefined); await f.click('Xem thêm'); assert.ok(f.button('Mở Chat 1'));
  assert.deepEqual(f.calls.filter(c => c[0] === 'list').at(-1), ['list', '2']);
});

test('a list response after account generation changes is not applied', async () => {
  const f = fixture(); await f.open(); let release; f.holdList(new Promise(resolve => { release = resolve; }));
  f.button('Lịch sử').props.onClick(); f.render(); f.switchAccount(); release(); await settle();
  assert.equal(f.button('Mở Chat 1'), undefined);
});

test('trash-only account keeps history launcher and can restore while generation is disabled', async () => {
  const f = fixture({ enabled: false, deletedOnly: true });
  await f.open(); await f.click('Lịch sử');
  assert.equal(f.button('＋ Mới').props.disabled, true);
  await f.click('Đã xóa gần đây'); assert.ok(f.button('Khôi phục Chat 1'));
  await f.click('Đóng'); await f.click('Trợ lý · Lịch sử'); await f.click('Lịch sử');
  await f.click('Đã xóa gần đây'); await f.click('Khôi phục Chat 1'); await f.click('Về lịch sử chat');
  assert.ok(f.button('Mở Chat 1')); await f.click('Mở Chat 1');
  assert.equal(f.nodes().find(n => n.type === 'input').props.disabled, true);
  assert.match(f.text(), /Hiện chỉ có thể xem lịch sử/);
  assert.deepEqual(f.calls.filter(c => c[0] === 'restore'), [['restore', uuid(1)]]);
  assert.equal(f.calls.filter(c => c[0] === 'create').length, 0);
});
