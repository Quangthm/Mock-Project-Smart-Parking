import { useEffect, useState, useSyncExternalStore, type FormEvent } from "react"
import { ParkingDateField } from "../../../components/forms/ParkingDateField"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { Modal } from "../../../components/ui/Modal"
import { PageHeader } from "../../../components/ui/PageHeader"
import { getSessionGeneration, subscribeAuthSession } from "../../../lib/authApi"
import { auditApi, auditErrorMessage, type AuditEvent, type AuditFilters, type AuditPage } from "./auditApi"

const uuid = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i
const dateTime = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "medium" })
const fields = [
  { name: "actorId", label: "Actor ID", maxLength: 36 },
  { name: "actorRole", label: "Actor role", maxLength: 50 },
  { name: "action", label: "Action", maxLength: 100 },
  { name: "lotId", label: "Parking lot ID", maxLength: 36 },
  { name: "originatingService", label: "Source service", maxLength: 100 },
  { name: "resourceType", label: "Resource type", maxLength: 100 },
  { name: "resourceId", label: "Resource ID", maxLength: 36 },
] as const
const columns = ["Timestamp", "Actor", "Role", "Action", "Source service", "Details"]

export function AuditLogView() {
  const generation = useSyncExternalStore(subscribeAuthSession, getSessionGeneration)
  return <AuditLogWorkspace key={generation} />
}

function AuditLogWorkspace() {
  const [draft, setDraft] = useState<AuditFilters>({})
  const [query, setQuery] = useState({ filters: {} as AuditFilters, page: 1 })
  const [result, setResult] = useState<AuditPage | null>(null)
  const [error, setError] = useState("")
  const [filterError, setFilterError] = useState("")
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const loading = !result && !error

  useEffect(() => {
    let current = true
    let pending = false

    async function fetchPage() {
      if (pending) return
      pending = true
      try {
        const data = await auditApi.list(query.filters, query.page)
        if (!current) return
        setResult(data)
        setError("")
      } catch (failure) {
        if (!current) return
        setResult(null)
        setError(auditErrorMessage(failure))
      } finally {
        pending = false
      }
    }

    function refreshOnReturn() {
      if (document.visibilityState === "visible") void fetchPage()
    }

    void fetchPage()
    document.addEventListener("visibilitychange", refreshOnReturn)
    return () => {
      current = false
      document.removeEventListener("visibilitychange", refreshOnReturn)
    }
  }, [query])

  function load(filters: AuditFilters, page: number) {
    setResult(null)
    setError("")
    setQuery({ filters, page })
  }

  function applyFilters(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const invalidId = fields.find(({ name }) => {
      const value = draft[name]?.trim()
      return name.endsWith("Id") && value && !uuid.test(value)
    })
    if (invalidId) {
      setFilterError(`Enter a valid UUID for ${invalidId.label.toLowerCase()}.`)
      return
    }
    if (draft.from && draft.to && draft.from > draft.to) {
      setFilterError("The start date must be on or before the end date.")
      return
    }
    setFilterError("")
    load(draft, 1)
  }

  return (
    <div className="space-y-5">
      <PageHeader title="Audit Log" variant="compact" description="Review account and system actions in one timeline." />
      <form className="audit-log-toolbar" onSubmit={applyFilters}>
        <span className="audit-log-count">
          <UntitledIcon name="activity" size={17} />
          {result ? `${result.totalCount} ${result.totalCount === 1 ? "event" : "events"}` : "Audit events"}
        </span>
        <input
          className="input sp-search-input audit-log-search"
          aria-label="Search audit events"
          value={draft.search ?? ""}
          onChange={(event) => setDraft({ ...draft, search: event.target.value })}
          placeholder="Search by action, service, or resource…"
          maxLength={200}
        />
        <div className="flex flex-wrap gap-2">
          <button className="btn-primary" type="submit">Apply filters</button>
          <button className="btn-outline" type="button" onClick={() => {
            setDraft({})
            setFilterError("")
            load({}, 1)
          }}>Reset</button>
        </div>
        <details className="w-full">
          <summary className="cursor-pointer font-semibold">More filters</summary>
          <div className="mt-3 grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
            {fields.map(({ name, label, maxLength }) => (
              <label key={name} className="grid content-start gap-2 text-sm font-semibold">
                {label}
                <input className="input w-full" value={draft[name] ?? ""} maxLength={maxLength}
                  onChange={(event) => setDraft({ ...draft, [name]: event.target.value })} />
              </label>
            ))}
            <ParkingDateField label="From date" value={draft.from ?? ""} max={draft.to || undefined}
              onChange={(from) => setDraft({ ...draft, from })} />
            <ParkingDateField label="To date" value={draft.to ?? ""} min={draft.from || undefined}
              onChange={(to) => setDraft({ ...draft, to })} />
          </div>
        </details>
        {filterError && <p role="alert" className="w-full text-sm text-[var(--danger)]">{filterError}</p>}
      </form>

      <div className="audit-log-table-wrap" aria-busy={loading}>
        <table role="table" className="sp-adaptive-table audit-log-table w-full border-collapse text-sm">
          <thead>
            <tr role="row" className="border-b border-[var(--border)] text-left text-[var(--muted)]">
              {columns.map((label) => <th key={label} role="columnheader" scope="col" className="px-3 py-2.5 font-semibold">{label}</th>)}
            </tr>
          </thead>
          <tbody>
            {result?.items.map((log) => (
              <tr key={log.id} role="row" className="border-b border-[var(--border)] last:border-b-0">
                <td role="cell" data-label="Timestamp" className="px-3 py-2 text-[var(--muted)]">
                  <time dateTime={log.occurredAt}>{dateTime.format(new Date(log.occurredAt))}</time>
                </td>
                <td role="cell" data-label="Actor" className="break-all px-3 py-2"><span>{log.actorId}</span></td>
                <td role="cell" data-label="Role" className="px-3 py-2 font-semibold"><span>{log.actorRole}</span></td>
                <td role="cell" data-label="Action" className="break-all px-3 py-2 font-mono text-xs text-[var(--primary)]"><span>{log.action}</span></td>
                <td role="cell" data-label="Source service" className="break-all px-3 py-2"><span>{log.originatingService}</span></td>
                <td role="cell" data-label="Details" className="px-3 py-2">
                  <button className="btn-outline whitespace-nowrap" type="button"
                    aria-label={`View details for ${log.action} at ${dateTime.format(new Date(log.occurredAt))}`}
                    onClick={() => setSelectedId(log.id)}>View details</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {loading && <p role="status" className="p-6 text-center text-[var(--muted)]">Loading audit events…</p>}
        {error && <div className="space-y-3 p-6 text-center">
          <p role="alert">{error}</p>
          <button className="btn-outline" type="button" onClick={() => load(query.filters, query.page)}>Try again</button>
        </div>}
        {result?.items.length === 0 && <p className="p-6 text-center text-[var(--muted)]">No projected events match these filters.</p>}
      </div>

      {result && (
        <div className="flex flex-wrap items-center justify-between gap-3">
          <p className="max-w-prose text-sm text-[var(--muted)]">{result.readModel.notice}</p>
          <div className="flex flex-wrap items-center gap-2">
            {result.totalPages > 0 && <>
              <button className="btn-outline" type="button" disabled={result.page <= 1}
                onClick={() => load(query.filters, result.page - 1)}>Previous</button>
              <span className="text-sm">Page {result.page} of {result.totalPages}</span>
              <button className="btn-outline" type="button" disabled={result.page >= result.totalPages}
                onClick={() => load(query.filters, result.page + 1)}>Next</button>
            </>}
            <button className="btn-outline" type="button" onClick={() => load(query.filters, result.page)}>Refresh</button>
          </div>
        </div>
      )}
      {selectedId && <AuditEventModal key={selectedId} id={selectedId} onClose={() => setSelectedId(null)} />}
    </div>
  )
}

function AuditEventModal({ id, onClose }: { id: string; onClose: () => void }) {
  const [event, setEvent] = useState<AuditEvent | null>(null)
  const [error, setError] = useState("")

  useEffect(() => {
    let current = true
    auditApi.detail(id).then(
      (data) => { if (current) setEvent(data) },
      (failure) => { if (current) setError(auditErrorMessage(failure)) },
    )
    return () => { current = false }
  }, [id])

  return (
    <Modal title="Audit event details" onClose={onClose}>
      {error && <p role="alert">{error}</p>}
      {!event && !error && <p role="status">Loading audit event…</p>}
      {event && <dl className="grid gap-x-5 gap-y-4 sm:grid-cols-2">
        {[
          ["Action", event.action],
          ["Source service", event.originatingService],
          ["Actor ID", event.actorId],
          ["Actor role", event.actorRole],
          ["Resource type", event.resourceType],
          ["Resource ID", event.resourceId],
          ["Occurred at", dateTime.format(new Date(event.occurredAt))],
          ["Projected at", dateTime.format(new Date(event.projectedAt))],
          ["Event ID", event.eventId],
          ["Audit record ID", event.id],
        ].map(([label, value]) => (
          <div key={label} className="min-w-0">
            <dt className="text-sm text-[var(--muted)]">{label}</dt>
            <dd className="break-words font-semibold">{value}</dd>
          </div>
        ))}
      </dl>}
    </Modal>
  )
}
