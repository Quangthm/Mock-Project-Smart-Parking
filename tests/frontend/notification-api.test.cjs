const assert = require('node:assert/strict')
const fs = require('node:fs')
const test = require('node:test')
const vm = require('node:vm')
const ts = require('../../FE/node_modules/typescript')

const source = fs.readFileSync(require.resolve('../../FE/src/lib/notificationApi.ts'), 'utf8')
const code = ts.transpileModule(source.replace('import.meta.env', 'environment'), {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
}).outputText

function fixture(response) {
  const calls = []
  const exports = {}
  vm.runInNewContext(code, {
    exports,
    environment: { VITE_NOTIFICATION_API_BASE_URL: 'https://notify.example.test/' },
    require: () => ({ request: async (...args) => {
      calls.push(args)
      if (response instanceof Error) throw response
      return response
    } }),
  })
  return { api: exports.notificationApi, calls }
}

test('bell loads IN_APP rows and uses isRead without sending a recipient override', async () => {
  const row = { id: 'n1', channel: 'IN_APP', isRead: false, status: 'DELIVERED' }
  const { api, calls } = fixture({ success: true, data: [row, { channel: 'EMAIL', isRead: false }] })
  assert.deepEqual(Array.from(await api.list()), [row])
  assert.deepEqual(calls, [['?limit=50', 'GET', undefined, '/api/v1/notifications', 'https://notify.example.test']])
})

test('read mutations use the authenticated notification endpoints', async () => {
  const { api, calls } = fixture({ success: true, data: { markedCount: 1 } })
  await api.markRead('n1')
  await api.markAllRead()
  assert.deepEqual(calls, [
    ['/n1/read', 'PATCH', undefined, '/api/v1/notifications', 'https://notify.example.test'],
    ['/mark-all-read', 'POST', undefined, '/api/v1/notifications', 'https://notify.example.test'],
  ])
})

test('a denied or invalid read fails without substituting local data', async () => {
  const denied = new Error('Forbidden')
  await assert.rejects(fixture(denied).api.list(), denied)
  await assert.rejects(fixture({ success: true, data: {} }).api.list(), /Invalid notification list/)
})
