const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const test = require('node:test');
const ts = require('../../FE/node_modules/typescript');
const uuid = '11111111-1111-4111-8111-111111111111';
test('trash list and restore use authenticated Assistant transport and validated selectors', async () => {
  const calls = [];
  const api = load({ request: async (...args) => { calls.push(args); return { success: true, data: { items: [], id: uuid } }; } });
  await api.deletedConversations('synthetic cursor');
  await api.restore(uuid);
  assert.equal(calls[0][0], '/conversations/deleted?cursor=synthetic%20cursor');
  assert.equal(calls[0][1], 'GET');
  assert.equal(calls[1][0], `/conversations/${uuid}/restore`);
  assert.equal(calls[1][1], 'POST');
  assert.equal(calls[1][3], '/api/assistant');
  assert.equal(calls[1][6].credentials, 'omit');
  assert.throws(() => api.restore('../other-account'), /INVALID_ASSISTANT_ID/);
});
function load({ request = async () => { throw Error('Unexpected private request'); }, fetch = async () => { throw Error('Unexpected public request'); }, base = 'https://localhost:5075', ensureAccessToken = async () => { throw Error('Unexpected token read'); }, getSessionGeneration = () => 1 } = {}) {
  const source = fs.readFileSync(require('node:path').join(__dirname, '../../FE/src/lib/assistantApi.ts'), 'utf8')
    .replace('import.meta.env.VITE_ASSISTANT_API_BASE_URL', JSON.stringify(base));
  const context = { exports: {}, URL, AbortSignal, crypto: { randomUUID: () => uuid }, fetch, require: name => {
    assert.equal(name, './authApi'); return { request, ensureAccessToken, getSessionGeneration };
  } };
  vm.runInNewContext(ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText, context);
  return context.exports.assistantApi;
}
test('guest uses correlation ID and sends no account token or cookie', async () => {
  let calls = 0;
  const api = load({ fetch: async (url, options) => {
    calls++; assert.equal(url, 'https://localhost:5075/api/assistant/guest/messages');
    assert.equal(options.credentials, 'omit'); assert.equal(options.redirect, 'error');
    assert.equal(options.headers.Authorization, undefined);
    assert.deepEqual(JSON.parse(options.body), { requestId: uuid, message: 'SmartPark là gì?', locale: 'auto' });
    return { ok: true, json: async () => ({ success: true, data: { reply: 'synthetic' } }) };
  } });
  assert.equal((await api.guest(' SmartPark là gì? ', 'auto')).reply, 'synthetic'); assert.equal(calls, 1);
});
test('operator FAQ sends the session bearer to the public endpoint only', async () => {
  const sent = [];
  const api = load({ ensureAccessToken: async () => 'synthetic-operator-token', fetch: async (url, options) => {
    sent.push(options); assert.equal(url, 'https://localhost:5075/api/assistant/guest/messages');
    assert.equal(options.credentials, 'omit');
    return { ok: true, json: async () => ({ success: true, data: { reply: 'synthetic' } }) };
  } });
  assert.equal((await api.guest('Kiểm khoản thu ở đâu?', 'auto', undefined, true)).reply, 'synthetic');
  assert.equal(sent[0].headers.Authorization, 'Bearer synthetic-operator-token');
  assert.deepEqual(JSON.parse(sent[0].body), { requestId: uuid, message: 'Kiểm khoản thu ở đâu?', locale: 'auto' });
});
test('operator FAQ without a usable session is sent anonymously', async () => {
  for (const ensureAccessToken of [async () => '', async () => { throw Error('Please sign in again.'); }]) {
    let headers;
    const api = load({ ensureAccessToken, fetch: async (_, options) => {
      headers = options.headers; return { ok: true, json: async () => ({ success: true, data: { reply: 'synthetic' } }) };
    } });
    await api.guest('Giờ mở cửa?', 'auto', undefined, true);
    assert.equal(headers.Authorization, undefined);
  }
});
test('operator FAQ drops a token from a session that changed during the refresh', async () => {
  let generation = 1; let headers;
  const api = load({ getSessionGeneration: () => generation, ensureAccessToken: async () => { generation = 2; return 'synthetic-other-token'; },
    fetch: async (_, options) => { headers = options.headers; return { ok: true, json: async () => ({ success: true, data: { reply: 'synthetic' } }) }; } });
  await api.guest('Giờ mở cửa?', 'auto', undefined, true);
  assert.equal(headers.Authorization, undefined);
});
test('private sends preserve request identity, auth handling and dedicated budget', async () => {
  let calls = 0; const controller = new AbortController();
  const body = { clientMessageId: uuid, expectedRevision: 2, message: 'my vehicles' };
  const api = load({ request: async (...args) => {
    calls++; assert.equal(args[0], `/conversations/${uuid}/messages`); assert.equal(args[1], 'POST');
    assert.equal(args[2], body); assert.equal(args[3], '/api/assistant'); assert.equal(args[4], 'https://localhost:5075');
    assert.equal(args[5], undefined); assert.equal(args[6].signal, controller.signal);
    assert.equal(args[6].timeoutMs, 30000); assert.equal(args[6].expireSessionOnUnauthorized, false);
    assert.equal(args[6].redirect, 'error'); assert.equal(args[6].credentials, 'omit');
    return { success: true, data: { state: 'running', clientMessageId: uuid } };
  } });
  assert.equal((await api.send(uuid, body, controller.signal)).state, 'running'); assert.equal(calls, 1);
});
test('unknown POST outcome propagates once; recovery explicitly looks up same ID', async () => {
  let calls = 0; const failure = new Error('synthetic network failure');
  const api = load({ request: async (path, method) => {
    calls++; if (method === 'POST') throw failure;
    assert.equal(path, `/conversations/${uuid}/requests/${uuid}`);
    return { success: true, data: { state: 'completed' } };
  } });
  await assert.rejects(api.send(uuid, { clientMessageId: uuid, expectedRevision: 0, message: 'my vehicles' }), e => e === failure);
  assert.equal(calls, 1); assert.equal((await api.result(uuid, uuid)).state, 'completed'); assert.equal(calls, 2);
});
test('explicit base required, unsafe origins never fall back to Demo/User', async () => {
  for (const base of ['', 'https://user:secret@example.test', 'https://example.test/path', 'https://example.test?key=x']) {
    const api = load({ base }); await assert.rejects(api.status(), /ASSISTANT_NOT_CONFIGURED/);
  }
});
test('invalid selectors/revisions/messages rejected before network', () => {
  const api = load();
  assert.throws(() => api.history('../private'), /INVALID_ASSISTANT_ID/);
  assert.throws(() => api.send(uuid, { clientMessageId: uuid, expectedRevision: -1, message: 'x' }), /INVALID_ASSISTANT_MESSAGE/);
  assert.throws(() => api.guest(' ', 'vi'), /INVALID_ASSISTANT_MESSAGE/);
});
test('public outage stays failure without retry or private fallback', async () => {
  let calls = 0;
  const api = load({ fetch: async () => { calls++; return { ok: false, status: 503 }; } });
  await assert.rejects(api.status(), e => e.status === 503); assert.equal(calls, 1);
});

test('optional structured origin stays outside chat text and preserves retry identity', async () => {
  const origin = { latitude: 10.123456, longitude: 105.654321, source: 'manual' };
  const body = { clientMessageId: uuid, expectedRevision: 0, message: 'Which vehicles are supported?', origin };
  const sent = [];
  const api = load({ request: async (...args) => {
    sent.push(args[2]);
    assert.equal(args[0], `/conversations/${uuid}/messages`);
    return { success: true, data: { state: 'completed' } };
  } });
  await api.send(uuid, body);
  await api.send(uuid, body);
  assert.equal(sent[0], body);
  assert.equal(sent[1], body);
  assert.equal(sent[0].message, 'Which vehicles are supported?');
  assert.deepEqual(sent[0].origin, origin);
});

test('guest optional origin is sent as a field with no private auth or coordinates in URL', async () => {
  const origin = { latitude: 10.123456, longitude: 105.654321, source: 'gps' };
  const api = load({ fetch: async (url, options) => {
    assert.equal(url, 'https://localhost:5075/api/assistant/guest/messages');
    assert.equal(options.headers.Authorization, undefined);
    assert.equal(options.credentials, 'omit');
    assert.deepEqual(JSON.parse(options.body), { requestId: uuid, message: 'Which vehicles are supported?', locale: 'en', origin });
    return { ok: true, json: async () => ({ success: true, data: {} }) };
  } });
  await api.guest('Which vehicles are supported?', 'en', undefined, false, origin);
});

test('both surfaces reject nonfinite, out-of-range or unknown origin before network', () => {
  const api = load();
  for (const origin of [null, {}, { latitude: NaN, longitude: 0, source: 'gps' },
    { latitude: 0, longitude: Infinity, source: 'manual' }, { latitude: 91, longitude: 0, source: 'gps' },
    { latitude: 0, longitude: -181, source: 'history' }, { latitude: 0, longitude: 0, source: 'foreign' }]) {
    assert.throws(() => api.send(uuid, { clientMessageId: uuid, expectedRevision: 0, message: 'FAQ', origin }), /INVALID_ASSISTANT_ORIGIN/);
    assert.throws(() => api.guest('FAQ', 'en', undefined, false, origin), /INVALID_ASSISTANT_ORIGIN/);
  }
});
