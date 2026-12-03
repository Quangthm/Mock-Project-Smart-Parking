const assert = require('node:assert/strict')
const fs = require('node:fs')
const test = require('node:test')
const vm = require('node:vm')
const ts = require('../../FE/node_modules/typescript')

const source = fs.readFileSync(require.resolve('../../FE/src/roles/admin/audit-log/auditApi.ts'), 'utf8')
const code = ts.transpileModule(
  source.replace('import.meta.env', 'environment'),
  { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } },
).outputText

class AuthApiError extends Error {
  constructor(status) {
    super('Raw service error')
    this.status = status
  }
}

function fixture(response, baseUrl) {
  const calls = []
  const exports = {}
  vm.runInNewContext(code, {
    exports,
    URLSearchParams,
    environment: { VITE_NOTIFICATION_API_BASE_URL: baseUrl },
    require: () => ({
      AuthApiError,
      request: async (...args) => {
        calls.push(args)
        if (response instanceof Error) throw response
        return response
      },
    }),
  })
  return { ...exports, calls }
}

const id = 'b1f2c3d4-0000-4000-8000-000000000001'

test('audit list sends applied filters and requested page to NotificationAuditService', async () => {
  const data = { items: [{ id }], totalCount: 21, page: 2, pageSize: 20, totalPages: 2 }
  const f = fixture({ success: true, data }, ' https://audit.example.test/ ')
  assert.equal(await f.auditApi.list({
    search: ' role & account ',
    actorId: id,
    actorRole: 'Admin',
    action: 'USER_LOCKED',
    originatingService: 'UserService',
    resourceType: 'UserAccount',
    resourceId: id,
    lotId: id,
    from: '2026-11-26',
    to: '2026-11-26',
  }, 2), data)
  assert.equal(f.calls.length, 1)
  const [url, method, body, prefix, host] = f.calls[0]
  assert.equal(method, 'GET')
  assert.equal(body, undefined)
  assert.equal(prefix, '/api/v1')
  assert.equal(host, 'https://audit.example.test')
  const { pathname, searchParams } = new URL(url, host)
  assert.equal(pathname, '/audit-projections')
  assert.deepEqual(Object.fromEntries(searchParams), {
    page: '2', pageSize: '20', search: 'role & account', actorId: id, actorRole: 'Admin',
    action: 'USER_LOCKED', originatingService: 'UserService', resourceType: 'UserAccount',
    resourceId: id, lotId: id,
    from: new Date(2026, 10, 26).toISOString(),
    to: new Date(2026, 10, 26, 23, 59, 59, 999).toISOString().replace('.999Z', '.9999999Z'),
  })
})

test('audit detail uses the read-only item endpoint and verifies the response identity', async () => {
  const f = fixture({ success: true, data: { id } })
  assert.equal((await f.auditApi.detail(id)).id, id)
  assert.deepEqual(Array.from(f.calls[0]), [
    '/audit-projections/' + id, 'GET', undefined, '/api/v1', 'http://localhost:5068',
  ])
  await assert.rejects(f.auditApi.detail('different-id'), /Invalid audit detail response/)
})

test('audit access denial reaches the caller and uses a safe error message', async () => {
  const denied = new AuthApiError(403)
  const f = fixture(denied)
  await assert.rejects(f.auditApi.list({ search: ' ' }, 1), denied)
  await assert.rejects(f.auditApi.detail(id), denied)
  assert.equal(f.calls[0][0], '/audit-projections?page=1&pageSize=20')
  assert.equal(f.auditErrorMessage(denied), 'Only administrators can access the audit log.')
})

test('an unexpected audit response fails instead of supplying local results', async () => {
  const f = fixture({ success: false, data: { items: [] } })
  await assert.rejects(f.auditApi.list({}, 1), /Invalid audit page response/)
})
