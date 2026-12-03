const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');
const ts = require('../../FE/node_modules/typescript');

const javascript = ts.transpileModule(fs.readFileSync(path.join(__dirname, '../../FE/src/lib/usersApi.ts'), 'utf8'), {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
}).outputText;

const expandedUser = {
  id: 'user-1',
  fullName: 'Managed User',
  email: 'managed@example.com',
  phone: '+84900000000',
  roles: ['operator'],
  status: 'disabled',
  createdAt: '2026-01-01T00:00:00Z',
  lockedUntil: null,
  isAdminLocked: true,
  adminLockedAt: '2026-01-02T00:00:00Z',
  adminLockedReason: 'policy violation',
  isAdminDisabled: true,
  adminDisabledAt: '2026-01-03T00:00:00Z',
  adminDisabledReason: 'account review',
  isProtectedAdmin: false,
  accounts: [{
    id: 'account-1',
    role: 'operator',
    roleCode: 'OPERATOR',
    status: 'disabled',
    tenantId: 'tenant-1',
    siteId: 'site-1',
    isAdminDisabled: true,
    adminDisabledAt: '2026-01-03T00:00:00Z',
    adminDisabledReason: 'account review',
    createdAt: '2026-01-01T00:00:00Z',
  }],
};

const plain = value => JSON.parse(JSON.stringify(value));

function fixture(response = { success: true, data: expandedUser }) {
  const calls = [];
  let current = response;
  const context = {
    exports: {},
    Error,
    URLSearchParams,
    crypto: { randomUUID: () => 'generated-key' },
    require: name => {
      if (name === './authApi') {
        return {
          request: async (requestPath, method, body, base) => {
            calls.push({ path: requestPath, method, body, base });
            return current;
          },
        };
      }
      if (name === './types') return {};
      throw new Error(`Unexpected import: ${name}`);
    },
  };
  vm.runInNewContext(javascript, context);
  return { usersApi: context.exports.usersApi, calls, respond: value => { current = value; } };
}

test('setUserStatus sends an explicit action, reason and idempotency key instead of a status toggle', async () => {
  const { usersApi, calls } = fixture();
  const updated = await usersApi.setUserStatus('user-1', { action: 'LOCK_USER', reason: '  policy violation  ' });
  assert.equal(calls.length, 1);
  const [call] = calls;
  assert.equal(call.path, '/user-1/status');
  assert.equal(call.method, 'PATCH');
  assert.equal(call.base, '/api/users');
  assert.deepEqual(plain(call.body), {
    action: 'LOCK_USER',
    reason: 'policy violation',
    idempotencyKey: 'generated-key',
  });
  assert.equal('status' in plain(call.body), false);
  assert.equal(updated.id, 'user-1');
  assert.equal(updated.status, 'disabled');
});

test('setUserStatus keeps a caller supplied idempotency key', async () => {
  const { usersApi, calls } = fixture();
  await usersApi.setUserStatus('user-1', { action: 'RE_ENABLE_USER', reason: 'appeal approved', idempotencyKey: 'retry-key' });
  assert.equal(calls[0].body.idempotencyKey, 'retry-key');
  assert.equal(calls[0].body.action, 'RE_ENABLE_USER');
});

test('setUserStatus rejects a blank reason before calling the API', async () => {
  const { usersApi, calls } = fixture();
  await assert.rejects(() => usersApi.setUserStatus('user-1', { action: 'DISABLE_USER', reason: '   ' }), /reason is required/i);
  assert.equal(calls.length, 0);
});

test('setAccountStatus targets the account status endpoint with an explicit action and reason', async () => {
  const { usersApi, calls } = fixture();
  const updated = await usersApi.setAccountStatus('user-1', 'account-1', {
    action: 'DISABLE_ACCOUNT',
    reason: 'shared device retired',
    idempotencyKey: 'account-key',
  });
  const [call] = calls;
  assert.equal(call.path, '/user-1/accounts/account-1/status');
  assert.equal(call.method, 'PATCH');
  assert.equal(call.base, '/api/users');
  assert.deepEqual(plain(call.body), {
    action: 'DISABLE_ACCOUNT',
    reason: 'shared device retired',
    idempotencyKey: 'account-key',
  });
  assert.equal(updated.accounts[0].isAdminDisabled, true);
});

test('setAccountStatus rejects a blank reason and supports re-enabling an account', async () => {
  const { usersApi, calls } = fixture();
  await assert.rejects(
    () => usersApi.setAccountStatus('user-1', 'account-1', { action: 'RE_ENABLE_ACCOUNT', reason: '' }),
    /reason is required/i,
  );
  assert.equal(calls.length, 0);
  await usersApi.setAccountStatus('user-1', 'account-1', { action: 'RE_ENABLE_ACCOUNT', reason: 'review complete' });
  assert.equal(calls[0].path, '/user-1/accounts/account-1/status');
  assert.equal(calls[0].body.action, 'RE_ENABLE_ACCOUNT');
});

test('list accepts the expanded managed user projection with accounts and admin flags', async () => {
  const { usersApi } = fixture({
    success: true,
    data: { items: [expandedUser], total: 1, page: 1, pageSize: 20 },
  });
  const page = await usersApi.list({ search: 'managed', role: 'operator', status: 'disabled', page: 1 });
  assert.equal(page.total, 1);
  const [user] = page.items;
  assert.equal(user.status, 'disabled');
  assert.equal(user.isProtectedAdmin, false);
  assert.equal(user.isAdminLocked, true);
  assert.equal(user.isAdminDisabled, true);
  assert.equal(user.adminDisabledReason, 'account review');
  assert.equal(user.accounts.length, 1);
  assert.equal(user.accounts[0].roleCode, 'OPERATOR');
  assert.equal(user.accounts[0].siteId, 'site-1');
});

test('get accepts login activity entries carrying an account id', async () => {
  const { usersApi } = fixture({
    success: true,
    data: {
      user: expandedUser,
      loginActivity: [
        { createdAt: '2026-01-04T00:00:00Z', expiresAt: '2026-01-05T00:00:00Z', isRevoked: true, accountId: 'account-1' },
      ],
    },
  });
  const detail = await usersApi.get('user-1');
  assert.equal(detail.user.id, 'user-1');
  assert.equal(detail.loginActivity.length, 1);
  assert.equal(detail.loginActivity[0].accountId, 'account-1');
  assert.equal(detail.loginActivity[0].isRevoked, true);
});

test('list rejects a malformed response instead of returning partial state', async () => {
  const { usersApi } = fixture({ success: true, data: { items: null } });
  await assert.rejects(() => usersApi.list({ search: '', role: '', status: '', page: 1 }), /Invalid user list response/);
});