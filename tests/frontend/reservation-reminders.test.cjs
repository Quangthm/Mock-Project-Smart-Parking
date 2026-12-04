const assert = require('node:assert/strict')
const fs = require('node:fs')
const test = require('node:test')
const vm = require('node:vm')
const ts = require('../../FE/node_modules/typescript')

const source = fs.readFileSync(require.resolve('../../FE/src/lib/reservationReminders.ts'), 'utf8')
const code = ts.transpileModule(source, {
  compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
}).outputText
const exportsObject = {}
vm.runInNewContext(code, { exports: exportsObject })
const { reservationReminders, currentReservationReminders, reservationReminderDetails } = exportsObject

const booking = {
  reservationId: 'reservation-a',
  siteId: 'site-a',
  state: 'CONFIRMED',
  start: '2026-12-01T03:00:00Z',
  end: '2026-12-01T04:00:00Z',
}

test('arrival and departure reminders become visible only within their approved time windows', () => {
  const schedule = reservationReminders([booking, booking])
  assert.equal(schedule.length, 2)
  const at = (time) => currentReservationReminders(schedule, Date.parse(`2026-12-01T${time}Z`))
  assert.equal(at('02:44:59').visible.length, 0)
  assert.equal(at('02:44:59').nextChange, Date.parse('2026-12-01T02:45:00Z'))
  assert.match(at('02:45:00').visible[0].id, /:start:/)
  assert.equal(at('03:00:00').visible.length, 0)
  assert.match(at('03:50:00').visible[0].id, /:end:/)
  assert.equal(at('04:00:00').visible.length, 0)
  assert.equal(at('04:00:00').nextChange, Infinity)
})

test('parking can receive an end reminder and terminal or unpaid bookings produce none', () => {
  const schedule = reservationReminders([
    { ...booking, state: 'PARKING' },
    ...['PENDING_PAYMENT', 'CANCELLED', 'COMPLETED', 'NO_SHOW'].map(state =>
      ({ ...booking, state, reservationId: state })),
    { ...booking, start: 'invalid', reservationId: 'invalid' },
  ])
  assert.equal(schedule.length, 1)
  assert.match(schedule[0].id, /:end:/)
})

test('a short booking does not announce the end before the booking starts', () => {
  const [, departure] = reservationReminders([{ ...booking, end: '2026-12-01T03:05:00Z' }])
  assert.equal(departure.showAt, Date.parse(booking.start))
})

test('English reminders show the booked time and real location in both views', () => {
  const [arrival, departure] = reservationReminders([{ ...booking, siteAddress: '72 Le Thanh Ton' }])
  assert.equal(arrival.title, 'Your parking reservation starts soon')
  assert.equal(departure.title, 'Your reserved parking time ends soon')
  assert.match(reservationReminderDetails(arrival).time, /^Starts /)
  assert.match(reservationReminderDetails(departure).time, /^Ends /)
  assert.equal(reservationReminderDetails(arrival, 'Vincom Center').location, 'Vincom Center · 72 Le Thanh Ton')
  assert.equal(reservationReminderDetails(reservationReminders([booking])[0]).location, 'Parking location unavailable')
})
