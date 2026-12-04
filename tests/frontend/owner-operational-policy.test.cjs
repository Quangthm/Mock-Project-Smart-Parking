const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const test = require('node:test')
const vm = require('node:vm')
const ts = require('../../FE/node_modules/typescript')

function load(file, imports, globals = {}) {
  const source = fs.readFileSync(path.join(__dirname, '../../FE/src', file), 'utf8')
    .replace(/import\.meta\.env\.\w+/g, 'undefined')
  const { outputText } = ts.transpileModule(source, {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022, jsx: ts.JsxEmit.ReactJSX },
  })
  const context = { exports: {}, Error, ...globals, require(name) {
    assert.ok(name in imports, `Unexpected import ${name}`)
    return imports[name]
  } }
  vm.runInNewContext(outputText, context)
  return context.exports
}

const stableDate = '2026-11-29T10:30:00.000Z'
const catalogue = {
  activeRevision: 1, activeSince: stableDate,
  policies: [{
    key: 'PAYMENT_HOLD_DURATION', category: 'RESERVATION_WINDOW', dataType: 'integer',
    unit: 'minutes', adminDefault: 15, adminBounds: { min: 5, max: 30 },
    configuredValue: null, effectiveValue: 15, source: 'ADMIN_DEFAULT', isConfigurable: true,
  }],
}
const site = '00000000-0000-4000-8000-000000000001'
const clone = value => JSON.parse(JSON.stringify(value))
const settle = () => new Promise(resolve => setImmediate(resolve))

test('policy client binds every request to the selected site and forwards the publication key', async () => {
  const calls = []
  const { lotPoliciesApi: api } = load('lib/lotPoliciesApi.ts', {
    './authApi': { request: async (...args) => { calls.push(args); return { success: true, data: null } } },
  })
  await api.catalogue(site)
  await api.draft(site)
  await api.saveDraft(site, { arrivalLateToleranceEnabled: false, interBookingBufferMinutes: 0 }, null)
  await api.publish(site, { mode: 'IMMEDIATE' }, 'test-key')
  await api.revisions(site, 2, 10)
  await api.snapshot(site, 3)
  assert.deepEqual(calls.map(([route, method]) => [route, method]), [
    [`/lots/${site}/policies/catalogue`, 'GET'],
    [`/lots/${site}/policies/draft`, 'GET'],
    [`/lots/${site}/policies/draft`, 'PUT'],
    [`/lots/${site}/policies/publish`, 'POST'],
    [`/lots/${site}/policies/revisions?page=2&pageSize=10`, 'GET'],
    [`/lots/${site}/policies/revisions/3`, 'GET'],
  ])
  assert.deepEqual(clone(calls[2][2]), { policies: { arrivalLateToleranceEnabled: false, interBookingBufferMinutes: 0 }, scheduledActivationAt: null })
  assert.equal(calls[3][3], '/api/v1')
  assert.deepEqual(clone(calls[3][5]), { 'Idempotency-Key': 'test-key' })
})

function nodes(tree) {
  if (Array.isArray(tree)) return tree.flatMap(nodes)
  if (!tree?.props) return []
  return [tree, ...nodes(tree.props.children)]
}

function text(tree) {
  if (Array.isArray(tree)) return tree.map(text).join(' ')
  return tree?.props ? text(tree.props.children) : String(tree ?? '')
}

class AuthApiError extends Error {
  constructor(status) { super('API rejected the request'); this.status = status }
}

function screen(api) {
  const values = []
  let cursor = 0, nextKey = 0
  const effects = []
  const jsx = (type, props) => type?.name === 'PolicyHistory' ? type(props) : ({ type, props })
  const { OperationalPolicyEditor } = load('roles/owner/policies/OperationalPolicyEditor.tsx', {
    react: {
      useState(initial) {
        const index = cursor++
        if (!(index in values)) values[index] = typeof initial === 'function' ? initial() : initial
        return [values[index], value => { values[index] = typeof value === 'function' ? value(values[index]) : value }]
      },
      useRef(initial) { const index = cursor++; return values[index] ??= { current: initial } },
      useEffect(effect, deps) {
        const index = cursor++, previous = values[index]
        if (previous && deps.every((dep, i) => Object.is(dep, previous.deps[i]))) return
        effects.push(() => {
          previous?.cleanup?.()
          values[index] = { deps, cleanup: effect() }
        })
      },
    },
    'react/jsx-runtime': { jsx, jsxs: jsx },
    '../../../components/forms/ParkingDateField': { ParkingDateField: 'parking-date-field' },
    '../../../components/ui/RoundedSelect': { RoundedSelect: 'select' },
    '../../../components/ui/useConfirmation': { useConfirmation: () => ({ confirm: async () => true, confirmation: null }) },
    '../../../lib/authApi': { AuthApiError, getSessionGeneration: () => 1 },
    '../../../lib/lotPoliciesApi': { lotPoliciesApi: api },
  }, { crypto: { randomUUID: () => `key-${++nextKey}` } })
  const render = (siteId = site) => {
    cursor = 0
    const tree = OperationalPolicyEditor({ siteId, siteName: 'Test Lot' })
    effects.splice(0).forEach(callback => callback())
    return tree
  }
  return { render }
}

test('save, schedule, retry after a lost response, then reopen the saved history', async () => {
  let draft = null, reads = 0
  const publications = []
  const { render } = screen({
    catalogue: async () => catalogue,
    draft: async () => { reads++; return draft },
    saveDraft: async (_id, values, scheduledActivationAt) => {
      draft = { targetRevision: 2, updatedAt: stableDate, policies: values, scheduledActivationAt }
      return { targetRevision: draft.targetRevision, updatedAt: draft.updatedAt }
    },
    publish: async (_id, body, key) => {
      publications.push({ body, key })
      draft = null
      if (publications.length === 1) throw new Error('Connection interrupted.')
      return { newRevision: 2, status: 'SCHEDULED', activatedAt: body.scheduledAt }
    },
    revisions: async () => ({ totalRevisions: 1, items: [{ revisionNumber: 2, status: 'SCHEDULED', effectiveFrom: stableDate }] }),
    snapshot: async (_id, revisionNumber) => ({ revisionNumber, policies: { paymentHoldDurationMinutes: 20 } }),
  })
  const find = predicate => nodes(render()).find(predicate)
  const publish = () => find(node => node.type === 'button' && node.props['aria-label'] === 'Publish policy')
  render(); await settle()
  assert.match(text(render()), /Inherits platform default/)
  assert.equal(publish().props.disabled, true)
  find(node => node.type?.name === 'OverrideInput').props.onChange(20)
  find(node => node.type === 'form').props.onSubmit({ preventDefault() {} })
  await settle()
  assert.equal(draft.policies.paymentHoldDurationMinutes, 20)
  assert.match(text(render()), /Draft saved/)
  const reopened = screen({ catalogue: async () => catalogue, draft: async () => draft })
  reopened.render(); await settle()
  assert.equal(nodes(reopened.render()).find(node => node.type?.name === 'OverrideInput').props.value, 20)
  find(node => node.type === 'select' && node.props.value === 'IMMEDIATE').props.onChange({ target: { value: 'SCHEDULED' } })
  const picker = find(node => node.type === 'parking-date-field')
  assert.equal(picker.props.withTime, true)
  assert.equal(picker.props.layout, 'booking')
  picker.props.onChange('2099-12-01T15:00')

  publish().props.onClick(); await settle()
  assert.match(text(render()), /Connection interrupted/)
  assert.equal(reads, 2)
  publish().props.onClick(); await settle()
  assert.deepEqual(clone(publications), [
    { body: { mode: 'SCHEDULED', scheduledAt: new Date('2099-12-01T15:00').toISOString() }, key: 'key-1' },
    { body: { mode: 'SCHEDULED', scheduledAt: new Date('2099-12-01T15:00').toISOString() }, key: 'key-1' },
  ])
  render(); await settle()
  assert.match(text(render()), /Version 2 scheduled for/)
  find(node => node.type === 'details').props.onToggle({ currentTarget: { open: true } })
  render(); await settle()
  assert.match(text(render()), /Version 2 .*Scheduled/)
  find(node => node.type === 'button' && text(node) === 'View values').props.onClick()
  render(); await settle()
  assert.match(text(render()), /Payment hold duration 20/)
})

test('publish asks the Owner to review again when a different draft was saved', async () => {
  let draft = { targetRevision: 2, updatedAt: stableDate, policies: { paymentHoldDurationMinutes: 19 } }
  const { render } = screen({
    catalogue: async () => catalogue,
    draft: async () => draft,
    publish: async () => assert.fail('The replacement draft must not be published from a stale view.'),
  })
  render(); await settle()
  draft = { ...draft, policies: { paymentHoldDurationMinutes: 21 } }
  nodes(render()).find(node => node.type === 'button' && node.props['aria-label'] === 'Publish policy').props.onClick()
  await settle()
  assert.match(text(render()), /draft changed on the server/)
  await settle()
  assert.equal(nodes(render()).find(node => node.type?.name === 'OverrideInput').props.value, 21)
})

test('a prior lot response cannot replace a forbidden result for the selected lot', async () => {
  let resolveOld
  const { render } = screen({
    catalogue: id => id === site
      ? new Promise(resolve => { resolveOld = resolve })
      : Promise.reject(new AuthApiError(403)),
    draft: async () => null,
  })
  render()
  render('another-site')
  await settle()
  resolveOld(catalogue)
  await settle()
  const current = render('another-site')
  assert.match(text(current), /do not have permission/)
  assert.doesNotMatch(text(current), /Active version/)
})
