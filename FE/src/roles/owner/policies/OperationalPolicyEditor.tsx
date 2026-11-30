import { useEffect, useRef, useState, type ReactNode } from "react"
import { ParkingDateField } from "../../../components/forms/ParkingDateField"
import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import { useConfirmation } from "../../../components/ui/useConfirmation"
import { AuthApiError, getSessionGeneration } from "../../../lib/authApi"
import {
  lotPoliciesApi,
  type PolicyCatalogue,
  type PolicyCatalogueItem,
  type PolicyDraft,
  type PolicyValue,
  type PolicyValues,
  type PublishPolicy,
} from "../../../lib/lotPoliciesApi"

const fields: Record<string, [field: string, label: string]> = {
  RESERVATION_MIN_DURATION: ["minReservationDurationMinutes", "Minimum booking duration"],
  RESERVATION_MAX_DURATION: ["maxReservationDurationHours", "Maximum booking duration"],
  MAX_ADVANCE_BOOKING: ["maxAdvanceBookingDays", "Advance booking limit"],
  INTER_BOOKING_BUFFER: ["interBookingBufferMinutes", "Buffer between bookings"],
  PAYMENT_HOLD_DURATION: ["paymentHoldDurationMinutes", "Payment hold duration"],
  ARRIVAL_LATE_TOLERANCE: ["arrivalLateToleranceMinutes", "Late arrival tolerance"],
  ARRIVAL_LATE_TOLERANCE_ENABLED: ["arrivalLateToleranceEnabled", "Allow late arrivals"],
  RESERVATION_PROTECTION_WINDOW: ["reservationProtectionWindowHours", "Reservation protection window"],
  ALLOCATION_LEAD_TIME: ["allocationLeadTimeMinutes", "Allocation lead time"],
  OCCUPANCY_VALIDITY_TIMESPAN: ["occupancyValidityTimespanHours", "Occupancy validity"],
  DRIVER_REALLOCATION_REQUEST_LIMIT: ["driverReallocationRequestLimit", "Driver reallocation request limit"],
  FACILITY_FAILURE_REFUND_LEAD_TIME: ["facilityFailureRefundLeadMinutes", "Refund lead time for facility failures"],
  PARKING_PRODUCT_ENABLED: ["parkingProductEnabled", "Parking pass availability"],
}
const groups: Record<string, string> = {
  RESERVATION_WINDOW: "Reservations",
  CHECKIN_TOLERANCE: "Check-in",
  ADVANCE_BOOKING: "Advance booking",
  PRODUCT_SUBSCRIPTION: "Parking passes",
}
const inputClass = "input w-full"
const pageSize = 10

function labelOf(key: string) {
  return fields[key]?.[1] ?? key.toLowerCase().replace(/_/g, " ").replace(/^./, letter => letter.toUpperCase())
}

function valueLabel(value: PolicyValue | undefined, unit?: string) {
  if (value == null) return "—"
  if (typeof value === "boolean") return value ? "Enabled" : "Disabled"
  if (typeof value === "object") return `Monthly ${value.monthly ? "on" : "off"} · Yearly ${value.yearly ? "on" : "off"}`
  return typeof value === "number" && unit && unit !== "count" ? `${value} ${unit}` : String(value).replace(/_/g, " ")
}

function dateLabel(value: string) {
  return new Date(value).toLocaleString()
}

function shortDateLabel(value: string) {
  return new Date(value).toLocaleDateString(undefined, { day: "numeric", month: "short", year: "numeric" })
}

function localDateValue(value?: string | null) {
  if (!value) return ""
  const date = new Date(value)
  return new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16)
}

function initialValues(catalogue: PolicyCatalogue, draft: PolicyDraft | null) {
  const values: PolicyValues = {}
  for (const item of catalogue.policies) {
    const field = fields[item.key]?.[0]
    if (item.isConfigurable && field) values[field] = (draft ? draft.policies[field] : item.configuredValue) ?? null
  }
  return values
}

function message(error: unknown) {
  if (error instanceof AuthApiError && error.status === 403) return "You do not have permission to manage policy for this parking lot."
  return error instanceof Error ? error.message : "The policy service could not complete this request."
}

function OverrideInput({ item, value, onChange }: {
  item: PolicyCatalogueItem
  value: PolicyValue | undefined
  onChange: (value: PolicyValue) => void
}) {
  const label = labelOf(item.key)
  if (item.dataType === "boolean") return <RoundedSelect aria-label={label} className="w-full"
    value={typeof value === "boolean" ? String(value) : ""} onChange={event => {
      const next = event.target.value
      onChange(next === "" ? null : next === "true")
    }}>
    <option value="">Inherit platform default</option><option value="true">Enabled</option><option value="false">Disabled</option>
  </RoundedSelect>
  if (item.dataType === "integer") return <input aria-label={label} className={inputClass} type="number" step="1"
    min={item.adminBounds?.min} max={item.adminBounds?.max}
    value={typeof value === "number" ? value : ""} placeholder="Inherit platform default"
    onChange={event => onChange(event.target.value === "" ? null : event.target.valueAsNumber)} />
  if (item.key !== "PARKING_PRODUCT_ENABLED") return null
  const flags = value && typeof value === "object" ? value : null
  const defaults = item.adminDefault && typeof item.adminDefault === "object" ? item.adminDefault : { monthly: false, yearly: false }
  return <fieldset className="space-y-2">
    <legend className="sr-only">{label}</legend>
    <label className="flex items-center gap-2">
      <input type="checkbox" checked={!flags} onChange={event => onChange(event.target.checked ? null : { ...defaults })} />
      Inherit platform default
    </label>
    {flags && (["monthly", "yearly"] as const).map(key => <label key={key} className="flex items-center gap-2 capitalize">
      <input type="checkbox" checked={flags[key]} onChange={event => onChange({ ...flags, [key]: event.target.checked })} />{key}
    </label>)}
  </fieldset>
}

export function OperationalPolicyEditor({ siteId, siteName, lotSelector }: {
  siteId: string
  siteName: string
  lotSelector?: ReactNode
}) {
  const [catalogue, setCatalogue] = useState<PolicyCatalogue>()
  const [saved, setSaved] = useState<PolicyDraft | null>(null)
  const [values, setValues] = useState<PolicyValues>({})
  const [pristine, setPristine] = useState<PolicyValues>({})
  const [loading, setLoading] = useState(true)
  const [reload, setReload] = useState(0)
  const [error, setError] = useState("")
  const [notice, setNotice] = useState("")
  const [busy, setBusy] = useState<"save" | "publish" | null>(null)
  const [mode, setMode] = useState<PublishPolicy["mode"]>("IMMEDIATE")
  const [schedule, setSchedule] = useState("")
  const [selectedGroup, setSelectedGroup] = useState("")
  const attempt = useRef<{ signature: string; key: string } | null>(null)
  const { confirm, confirmation } = useConfirmation()
  const dirty = values !== pristine && JSON.stringify(values) !== JSON.stringify(pristine)
  const categories = [...new Set(catalogue?.policies.map(item => item.category))]
  const activeGroup = categories.includes(selectedGroup) ? selectedGroup : categories[0]
  const draftStatus = dirty ? "Unsaved changes" : saved ? `Draft saved · Version ${saved.targetRevision}` : "No saved draft"

  useEffect(() => {
    let current = true
    setLoading(true)
    setError("")
    Promise.all([lotPoliciesApi.catalogue(siteId), lotPoliciesApi.draft(siteId)]).then(([effective, draft]) => {
      if (!current) return
      setCatalogue(effective)
      setSaved(draft)
      const starting = initialValues(effective, draft)
      setValues(starting)
      setPristine(starting)
      const scheduled = draft?.scheduledActivationAt && Date.parse(draft.scheduledActivationAt) > Date.now()
        ? draft.scheduledActivationAt : null
      setMode(scheduled ? "SCHEDULED" : "IMMEDIATE")
      setSchedule(localDateValue(scheduled))
    }).catch(cause => {
      if (!current) return
      setCatalogue(undefined)
      setError(message(cause))
    }).finally(() => { if (current) setLoading(false) })
    return () => { current = false }
  }, [siteId, reload])

  async function saveDraft() {
    if (busy || !catalogue) return
    for (const item of catalogue.policies) {
      const field = fields[item.key]?.[0]
      if (!field || !item.isConfigurable || item.dataType !== "integer") continue
      const value = values[field]
      const bounds = item.adminBounds
      if (value == null || (
        typeof value === "number" && Number.isInteger(value) && (!bounds || (value >= bounds.min && value <= bounds.max))
      )) continue
      setSelectedGroup(item.category)
      setError(bounds
        ? `${labelOf(item.key)} must be a whole number from ${bounds.min} to ${bounds.max}.`
        : `${labelOf(item.key)} must be a whole number.`)
      return
    }
    const scheduledActivationAt = saved?.scheduledActivationAt && Date.parse(saved.scheduledActivationAt) > Date.now()
      ? saved.scheduledActivationAt : null
    setBusy("save")
    setError("")
    setNotice("")
    try {
      const draft = await lotPoliciesApi.saveDraft(siteId, values, scheduledActivationAt)
      setSaved({ ...draft, policies: values, scheduledActivationAt })
      setPristine(values)
      attempt.current = null
      setNotice("Draft saved.")
    } catch (cause) {
      setError(message(cause))
    } finally {
      setBusy(null)
    }
  }

  async function publishDraft() {
    if (busy || !saved || !catalogue || dirty) return
    const scheduledAt = Date.parse(schedule)
    if (mode === "SCHEDULED" && !(scheduledAt > Date.now())) {
      setError("Choose an activation time in the future.")
      return
    }
    const body: PublishPolicy = mode === "SCHEDULED"
      ? { mode, scheduledAt: new Date(scheduledAt).toISOString() } : { mode }
    const session = getSessionGeneration()
    const confirmed = await confirm({
      title: "Publish parking policy?",
      description: body.mode === "SCHEDULED"
        ? `The saved draft for ${siteName} will take effect on ${dateLabel(body.scheduledAt)}.`
        : `The saved draft for ${siteName} will take effect immediately.`,
      confirmLabel: "Publish policy",
    })
    if (!confirmed || session !== getSessionGeneration()) return

    const signature = JSON.stringify([saved.targetRevision, saved.updatedAt, body])
    setBusy("publish")
    setError("")
    setNotice("")
    try {
      if (attempt.current?.signature !== signature) {
        const latestDraft = await lotPoliciesApi.draft(siteId)
        if (!latestDraft || latestDraft.targetRevision !== saved.targetRevision ||
            Date.parse(latestDraft.updatedAt) !== Date.parse(saved.updatedAt) ||
            JSON.stringify(initialValues(catalogue, latestDraft)) !== JSON.stringify(initialValues(catalogue, saved))) {
          setNotice("The draft changed on the server. Review it before publishing.")
          setReload(value => value + 1)
          return
        }
        attempt.current = { signature, key: crypto.randomUUID() }
      }
      if (session !== getSessionGeneration()) return
      const result = await lotPoliciesApi.publish(siteId, body, attempt.current.key)
      attempt.current = null
      setSaved(null)
      setNotice(`Version ${result.newRevision} ${result.status === "SCHEDULED" ? "scheduled for" : "published on"} ${dateLabel(result.activatedAt)}.`)
      setReload(value => value + 1)
    } catch (cause) {
      if (cause instanceof AuthApiError && cause.status >= 400 && cause.status < 500 && cause.status !== 408) attempt.current = null
      setError(message(cause))
    } finally {
      setBusy(null)
    }
  }

  return <div className="grid min-w-0 gap-5">
    <div className="grid min-w-0 grid-cols-2 gap-x-3 gap-y-3 rounded-xl border border-[var(--border)] bg-[var(--raised)] p-3 sm:grid-cols-[minmax(0,2fr)_minmax(0,1.3fr)_minmax(0,1fr)] sm:gap-4 sm:p-5">
      <div className="col-span-2 min-w-0 sm:col-span-1">
        {lotSelector ?? <div><p className="text-xs text-[var(--muted)]">Parking lot</p><p className="break-words font-medium">{siteName}</p></div>}
      </div>
      <div className="min-w-0 border-t border-[var(--border)] pt-2 sm:border-l sm:border-t-0 sm:pl-4 sm:pt-0">
        <p className="text-xs text-[var(--muted)]">Currently applied</p>
        <p className="mt-1 text-sm font-semibold">{catalogue ? `Active version ${catalogue.activeRevision}` : "—"}</p>
        {catalogue && <p className="mt-0.5 text-xs text-[var(--muted)]" title={dateLabel(catalogue.activeSince)}>Since {shortDateLabel(catalogue.activeSince)}</p>}
      </div>
      <div className="min-w-0 border-t border-[var(--border)] pt-2 sm:border-l sm:border-t-0 sm:pl-4 sm:pt-0">
        <p className="text-xs text-[var(--muted)]">Working draft</p>
        <p className={`mt-1 text-sm font-semibold ${dirty ? "text-[var(--primary)]" : ""}`}>{catalogue ? draftStatus : "—"}</p>
      </div>
    </div>
    {error && !catalogue && <p role="alert" className="text-sm text-[var(--danger)]">{error}</p>}
    {loading ? <p role="status" className="text-sm">Loading operational policy…</p> : !catalogue ? (
      <button type="button" className="btn-outline justify-self-start" onClick={() => setReload(value => value + 1)}>Try again</button>
    ) : <>
      <form noValidate className="min-w-0" onSubmit={event => { event.preventDefault(); void saveDraft() }}>
        <div role="group" aria-label="Policy categories" className="grid grid-cols-2 gap-1 rounded-lg border border-[var(--border)] bg-[var(--raised)] p-1 sm:flex sm:flex-wrap">
          {categories.map(category => <button key={category} type="button" aria-pressed={category === activeGroup}
            className={`min-w-0 min-h-11 rounded-md px-3 py-2 text-left text-sm font-medium transition-colors ${category === activeGroup
              ? "bg-[var(--card)] text-[var(--primary)] ring-1 ring-inset ring-[var(--primary)]"
              : "text-[var(--muted)] hover:bg-[var(--card)] hover:text-[var(--fg)]"}`}
            onClick={() => setSelectedGroup(category)}>
            {groups[category] ?? labelOf(category)}
          </button>)}
        </div>
        <fieldset disabled={Boolean(busy)} className="mt-4 min-w-0">
          <legend className="sr-only">Operational policy overrides</legend>
          {activeGroup && <section className="min-w-0 divide-y divide-[var(--border)] rounded-t-xl border border-[var(--border)] border-b-0">
              {catalogue.policies.filter(item => item.category === activeGroup).map(item => {
                const field = fields[item.key]?.[0]
                return <div key={item.key} className="grid min-w-0 items-start gap-3 p-4 lg:grid-cols-[minmax(0,1.25fr)_minmax(0,1.7fr)_minmax(0,1.5fr)]">
                  <div className="min-w-0">
                    <p className="break-words text-sm font-semibold">{labelOf(item.key)}</p>
                    <p className="mt-0.5 text-xs text-[var(--muted)]">{item.source === "OWNER_OVERRIDE" ? "Customized for this lot" : "Inherits platform default"}</p>
                  </div>
                  <dl className="grid min-w-0 grid-cols-2 gap-3 text-sm">
                    <div><dt className="text-xs text-[var(--muted)]">Currently applied</dt><dd className="mt-1 font-semibold tabular-nums">{valueLabel(item.effectiveValue, item.unit)}</dd></div>
                    <div><dt className="text-xs text-[var(--muted)]">Platform default</dt><dd className="mt-1 text-[var(--muted)] tabular-nums">{valueLabel(item.adminDefault, item.unit)}</dd></div>
                  </dl>
                  {item.isConfigurable && field ? <div className="grid min-w-0 gap-1 text-sm">
                    <span className="text-xs font-medium">Draft value</span>
                    <OverrideInput item={item} value={values[field]} onChange={value => {
                      setValues(current => ({ ...current, [field]: value }))
                      setNotice("")
                    }} />
                    {item.adminBounds && <small className="text-[var(--muted)]">{item.adminBounds.min}–{item.adminBounds.max} {item.unit}</small>}
                  </div> : <p className="text-sm text-[var(--muted)]">Read only</p>}
                </div>
              })}
            </section>}
        </fieldset>
        <div aria-label="Draft and publication actions" className={`${dirty || saved ? "sticky" : "sm:sticky"} bottom-0 z-10 grid min-w-0 items-end gap-2 rounded-b-xl border border-[var(--border)] bg-[var(--card)] p-3 shadow-[0_-4px_12px_#1524220a] sm:gap-3 sm:p-4 xl:grid-cols-[minmax(0,1fr)_auto]`}>
          <div className={`grid min-w-0 items-end gap-2 ${mode === "SCHEDULED" ? "sm:grid-cols-2" : "grid-cols-2"}`}>
            <div className="grid min-w-0 gap-1 text-sm">
              <span className="text-xs font-medium">When to apply</span>
              <RoundedSelect className="min-w-0" aria-label="Policy activation" value={mode} disabled={Boolean(busy)} onChange={event => setMode(event.target.value as PublishPolicy["mode"])}>
                <option value="IMMEDIATE">Now</option><option value="SCHEDULED">Schedule</option>
              </RoundedSelect>
            </div>
            {mode === "SCHEDULED" && (
              <ParkingDateField label="Activation time (local)" value={schedule} onChange={setSchedule}
                min={localDateValue(new Date(Date.now() + 60_000).toISOString())} withTime layout="booking" disabled={Boolean(busy)} />
            )}
            {mode === "IMMEDIATE" && (!saved || dirty) && !error && !notice &&
              <p className="pb-1 text-xs text-[var(--muted)]">Save your draft before publishing.</p>}
          </div>
          <div className="grid grid-cols-2 gap-2 sm:flex sm:flex-wrap sm:justify-end">
            <button type="submit" className="btn-outline min-h-11 min-w-0 justify-center whitespace-normal px-3 text-sm"
              disabled={Boolean(busy) || (!dirty && Boolean(saved))}>
              {busy === "save" ? "Saving…" : "Save draft"}
            </button>
            <button type="button" className="btn-primary min-h-11 min-w-0 justify-center whitespace-normal px-3 text-sm"
              aria-label="Publish policy" disabled={!saved || dirty || Boolean(busy)} onClick={() => void publishDraft()}>
              {busy === "publish" ? "Publishing…" : "Publish"}
            </button>
          </div>
          {error ? <p role="alert" className="text-sm text-[var(--danger)] xl:col-span-2">{error}</p>
            : notice ? <p role="status" className="text-sm font-medium xl:col-span-2">{notice}</p>
            : mode === "SCHEDULED" && (!saved || dirty) && <p className="text-xs text-[var(--muted)] xl:col-span-2">Save your draft before publishing.</p>}
        </div>
      </form>
    </>}
    <PolicyHistory siteId={siteId} refresh={reload} />
    {confirmation}
  </div>
}

function PolicyHistory({ siteId, refresh }: { siteId: string; refresh: number }) {
  const [open, setOpen] = useState(false)
  const [page, setPage] = useState(1)
  const [history, setHistory] = useState<Awaited<ReturnType<typeof lotPoliciesApi.revisions>>>()
  const [revision, setRevision] = useState<number>()
  const [snapshot, setSnapshot] = useState<Awaited<ReturnType<typeof lotPoliciesApi.snapshot>>>()
  const [historyError, setHistoryError] = useState("")
  const [snapshotError, setSnapshotError] = useState("")
  const [retry, setRetry] = useState(0)
  useEffect(() => {
    if (!open) return
    let current = true
    setHistory(undefined)
    setHistoryError("")
    lotPoliciesApi.revisions(siteId, page, pageSize).then(
      data => { if (current) setHistory(data) },
      cause => { if (current) setHistoryError(message(cause)) },
    )
    return () => { current = false }
  }, [siteId, open, page, refresh, retry])
  useEffect(() => {
    if (!open || revision === undefined) return
    let current = true
    setSnapshot(undefined)
    setSnapshotError("")
    lotPoliciesApi.snapshot(siteId, revision).then(
      data => { if (current) setSnapshot(data) },
      cause => { if (current) setSnapshotError(message(cause)) },
    )
    return () => { current = false }
  }, [siteId, open, revision, refresh])

  return <details className="rounded-xl border border-[var(--border)] p-3" onToggle={event => setOpen(event.currentTarget.open)}>
    <summary className="cursor-pointer font-semibold">Version history</summary>
    {open && <div className="mt-3 grid gap-2 text-sm">
      {historyError ? <div role="alert"><p>{historyError}</p><button type="button" className="btn-outline mt-2" onClick={() => setRetry(value => value + 1)}>Try history again</button></div>
        : !history ? <p role="status">Loading versions…</p>
        : !history.items.length ? <p>No published versions for this parking lot yet.</p> : <>
          <ul className="divide-y divide-[var(--border)]">
            {history.items.map(item => <li key={item.revisionNumber} className="flex flex-wrap items-center justify-between gap-2 py-2">
              <div>
                <strong>Version {item.revisionNumber}</strong>
                <p className="text-[var(--muted)]">{labelOf(item.status)} · {dateLabel(item.effectiveFrom)}</p>
                {item.publishNote && <p className="break-words">{item.publishNote}</p>}
              </div>
              <button type="button" className="btn-outline" aria-expanded={revision === item.revisionNumber}
                onClick={() => setRevision(current => current === item.revisionNumber ? undefined : item.revisionNumber)}>
                {revision === item.revisionNumber ? "Hide values" : "View values"}
              </button>
            </li>)}
          </ul>
          {history.totalRevisions > pageSize && <div className="flex flex-wrap items-center gap-2">
            <button type="button" className="btn-outline" disabled={page === 1} onClick={() => { setRevision(undefined); setPage(value => value - 1) }}>Previous</button>
            <span>Page {page} of {Math.ceil(history.totalRevisions / pageSize)}</span>
            <button type="button" className="btn-outline" disabled={page * pageSize >= history.totalRevisions} onClick={() => { setRevision(undefined); setPage(value => value + 1) }}>Next</button>
          </div>}
        </>}
      {revision !== undefined && (snapshotError ? <p role="alert">{snapshotError}</p>
        : snapshot?.revisionNumber === revision ? <dl className="grid gap-2 rounded-lg bg-[var(--bg)] p-3 sm:grid-cols-2">
          {Object.entries(snapshot.policies).map(([key, value]) => (
            <div key={key}><dt className="text-[var(--muted)]">{Object.values(fields).find(([field]) => field === key)?.[1] ?? key}</dt>
              <dd>{value === null ? "Inherited" : valueLabel(value)}</dd></div>
          ))}
        </dl> : <p role="status">Loading version {revision}…</p>)}
    </div>}
  </details>
}
