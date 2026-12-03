import { useEffect, useState, type FormEvent } from "react"
import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import {
  siteTariffsApi, TariffSaveNeedsRefresh, tariffVehicleTypes, type SiteTariff, type SiteTariffInput,
  type TariffRevision, type TariffTimeBlock, type TariffVehicleType,
} from "../../../lib/siteTariffsApi"

const vietnamTimeZone = "Asia/Ho_Chi_Minh"
const dateFormat = new Intl.DateTimeFormat("en-GB", {
  dateStyle: "medium", timeStyle: "short", timeZone: vietnamTimeZone,
})
const rateFormat = new Intl.NumberFormat("en-US")
const vehicleLabels: Record<TariffVehicleType, string> = {
  CAR: "Car", MOTORCYCLE: "Motorcycle", OVERSIZED: "Oversized vehicle",
}
const roundingOptions = [
  ["HALF_UP_THOUSAND", "Nearest 1,000 VND"],
  ["HALF_UP_WHOLE_VND", "Nearest 1 VND"],
  ["CEILING_WHOLE_VND", "Round up to 1 VND"],
  ["CEILING_THOUSAND", "Round up to 1,000 VND"],
] as const
const headingClass = "text-sm font-semibold"
const noticeClass = "rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 text-sm"

function errorMessage(error: unknown) {
  return error instanceof Error ? error.message : "Could not complete the request. Try again."
}

function RevisionDetails({ revision }: { revision: TariffRevision }) {
  return <div className="grid min-w-0 gap-2 text-sm">
    <p className="text-[var(--muted)]">
      {dateFormat.format(new Date(revision.effectiveFrom))}
      {revision.effectiveTo && ` – ${dateFormat.format(new Date(revision.effectiveTo))}`} (Vietnam time)
    </p>
    <ul className="grid gap-1">
      {revision.timeBlocks.map((block, index) => <li key={`${block.blockCode}-${index}`} className="flex flex-wrap justify-between gap-x-4">
        <span>{block.startTime === "00:00" && block.endTime === "00:00" ? "All day" : `${block.startTime} – ${block.endTime}`}</span>
        <span className="font-semibold tabular-nums">{rateFormat.format(block.ratePerHourVnd)} VND/hour</span>
      </li>)}
    </ul>
    <p className="text-[var(--muted)]">{revision.freeParkingGraceMinutes} min grace period · {revision.timeZoneId}</p>
  </div>
}

function TariffHistory({ siteId, vehicleType }: { siteId: string; vehicleType: TariffVehicleType }) {
  const [result, setResult] = useState<{ data: TariffRevision[] } | { error: string }>()
  const [attempt, setAttempt] = useState(0)

  useEffect(() => {
    const controller = new AbortController()
    siteTariffsApi.history(siteId, vehicleType, controller.signal).then(
      data => { if (!controller.signal.aborted) setResult({ data }) },
      error => { if (!controller.signal.aborted) setResult({ error: errorMessage(error) }) },
    )
    return () => controller.abort()
  }, [siteId, vehicleType, attempt])

  return <section id="owner-rate-history" aria-label="Tariff revision history" className="grid gap-3 border-t border-[var(--border)] pt-4">
    <h3 className={headingClass}>Revision history</h3>
    {!result && <p role="status" className="text-sm">Loading revision history…</p>}
    {result && "error" in result && <div className="flex flex-wrap items-center gap-3">
      <p role="alert" className="text-sm text-[var(--badge-danger-strong)]">{result.error}</p>
      <button className="btn-outline" type="button" onClick={() => { setResult(undefined); setAttempt(value => value + 1) }}>Retry history</button>
    </div>}
    {result && "data" in result && (result.data.length === 0
      ? <p className="text-sm text-[var(--muted)]">No revisions recorded yet.</p>
      : <div className="grid gap-2">{result.data.map(revision => <div key={revision.revisionId} className={noticeClass}>
        <p className={`mb-2 ${headingClass}`}>Revision {revision.revisionNumber}</p>
        <RevisionDetails revision={revision} />
      </div>)}</div>)}
  </section>
}

type EditableBlock = Omit<TariffTimeBlock, "ratePerHourVnd"> & { ratePerHourVnd: string }
const fullDay: EditableBlock = { blockCode: "ALL_DAY", startTime: "00:00", endTime: "00:00", ratePerHourVnd: "" }

function buildTimeBlocks(blocks: EditableBlock[]): TariffTimeBlock[] {
  const slices: Array<[number, number]> = []
  const minutes = (time: string) => Number(time.slice(0, 2)) * 60 + Number(time.slice(3))
  const timePattern = /^(?:[01]\d|2[0-3]):[0-5]\d$/

  const values = blocks.map((block, index) => {
    const { startTime, endTime, ratePerHourVnd } = block
    if (!timePattern.test(startTime) || !timePattern.test(endTime)) throw new Error(`Set both times for period ${index + 1}.`)
    const rate = Number(ratePerHourVnd)
    if (!/^\d+$/.test(ratePerHourVnd) || !Number.isSafeInteger(rate)) throw new Error(`Enter a valid whole VND amount for period ${index + 1}.`)
    const [start, end] = [minutes(startTime), minutes(endTime)]
    if (start === 0 && end === 0 && blocks.length === 1) slices.push([0, 1440])
    else if (start === end) throw new Error(`Period ${index + 1} must have different start and end times.`)
    else if (start < end) slices.push([start, end])
    else {
      slices.push([start, 1440])
      if (end > 0) slices.push([0, end])
    }
    return { ...block, ratePerHourVnd: rate }
  })

  let coveredUntil = 0
  for (const [start, end] of slices.sort((a, b) => a[0] - b[0])) {
    if (start < coveredUntil) throw new Error("Rate periods must not overlap.")
    if (start > coveredUntil) throw new Error("Rate periods must cover all 24 hours.")
    coveredUntil = end
  }
  if (coveredUntil !== 1440) throw new Error("Rate periods must cover all 24 hours.")
  return values
}

function RateForm({ tariff, busy, saving, onCancel, onSave }: {
  tariff?: SiteTariff
  busy: boolean
  saving: boolean
  onCancel: () => void
  onSave: (input: SiteTariffInput) => Promise<void>
}) {
  const baseRevision = tariff?.activeRevision ?? tariff?.scheduledRevisions[0]
  const [name, setName] = useState(tariff?.name ?? "")
  const [blocks, setBlocks] = useState<EditableBlock[]>(() => baseRevision?.timeBlocks.length
    ? baseRevision.timeBlocks.map(block => ({ ...block, ratePerHourVnd: String(block.ratePerHourVnd) }))
    : [fullDay])
  const [grace, setGrace] = useState(String(baseRevision?.freeParkingGraceMinutes ?? 15))
  const [rounding, setRounding] = useState(baseRevision?.roundingMode ?? "HALF_UP_THOUSAND")
  const [schedule, setSchedule] = useState(false)
  const [activation, setActivation] = useState("")
  const [error, setError] = useState("")

  function updateBlock(index: number, patch: Partial<EditableBlock>) {
    setBlocks(current => current.map((block, position) => position === index ? { ...block, ...patch } : block))
  }

  function addBlock() {
    let suffix = blocks.length + 1
    while (blocks.some(block => block.blockCode === `PERIOD_${suffix}`)) suffix += 1
    const allDay = blocks.length === 1 && blocks[0].startTime === "00:00" && blocks[0].endTime === "00:00"
    const existing = allDay ? [{ ...blocks[0], endTime: "18:00" }] : blocks
    setBlocks([...existing, { blockCode: `PERIOD_${suffix}`, startTime: allDay ? "18:00" : "", endTime: allDay ? "00:00" : "", ratePerHourVnd: "" }])
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (saving || busy) return
    setError("")
    try {
      const graceMinutes = Number(grace)
      if (!/^\d+$/.test(grace) || graceMinutes > 2147483647) throw new Error("Enter a valid whole number of grace minutes.")
      const effectiveFrom = schedule ? new Date(`${activation}:00+07:00`) : null
      if (effectiveFrom && !(effectiveFrom.getTime() > Date.now())) throw new Error("Choose a future activation time in Vietnam time.")
      const input: SiteTariffInput = {
        name: name.trim() || undefined,
        freeParkingGraceMinutes: graceMinutes,
        timeZoneId: baseRevision?.timeZoneId || vietnamTimeZone,
        roundingMode: rounding,
        effectiveFrom: effectiveFrom?.toISOString() ?? null,
        timeBlocks: buildTimeBlocks(blocks),
      }
      await onSave(input)
    } catch (failure) {
      setError(errorMessage(failure))
    }
  }

  return <form onSubmit={submit} className="rounded-xl border border-[var(--border)] p-4">
    <h3 className="mb-3 font-semibold">{tariff ? "Edit tariff" : "Create tariff"}</h3>
    <fieldset disabled={saving} className="grid min-w-0 gap-4">
      <div className="grid gap-3 sm:grid-cols-2">
        <label className="grid min-w-0 gap-1 text-sm">Tariff name (optional)
          <input className="input min-w-0" maxLength={100} value={name} onChange={event => setName(event.target.value)} />
        </label>
        <label className="grid min-w-0 gap-1 text-sm">Grace period (minutes)
          <input className="input min-w-0" type="number" min={0} max={2147483647} step={1} required value={grace} onChange={event => setGrace(event.target.value)} />
        </label>
        <label className="grid min-w-0 gap-1 text-sm">Rounding
          <RoundedSelect className="input min-w-0" value={rounding} onChange={event => setRounding(event.target.value)}>
            {roundingOptions.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
          </RoundedSelect>
        </label>
        <label className="grid min-w-0 gap-1 text-sm">Activation
          <RoundedSelect className="input min-w-0" value={schedule ? "scheduled" : "now"} onChange={event => setSchedule(event.target.value === "scheduled")}>
            <option value="now">Apply now</option>
            <option value="scheduled">Schedule</option>
          </RoundedSelect>
        </label>
      </div>
      {schedule && <label className="grid min-w-0 gap-1 text-sm sm:max-w-xs">Effective from (Vietnam time)
        <input className="input min-w-0" type="datetime-local" required value={activation} onChange={event => setActivation(event.target.value)} />
      </label>}
      <div className="grid min-w-0 gap-3">
        <div>
          <h4 className={headingClass}>Rate periods</h4>
          <p className="text-sm text-[var(--muted)]">Cover all 24 hours in {baseRevision?.timeZoneId || vietnamTimeZone}. Use 00:00 to 00:00 for a single all-day rate.</p>
        </div>
        {blocks.map((block, index) => {
          const allDay = blocks.length === 1 && block.startTime === "00:00" && block.endTime === "00:00"
          const nextDay = block.startTime !== "" && block.endTime !== "" && block.endTime < block.startTime

          return <fieldset key={block.blockCode + index} className="@container grid min-w-0 gap-2 rounded-xl border border-[var(--border)] p-3">
            <legend className="px-1 text-xs font-semibold">Period {index + 1}{allDay && <span className="ml-2 rounded-full bg-[var(--active)] px-2 py-0.5 text-[var(--primary)]">All day</span>}</legend>
            <div className="grid min-w-0 items-end gap-3 @min-[42rem]:grid-cols-[minmax(0,2fr)_minmax(0,1fr)]">
              <div className="grid min-w-0 items-end gap-2 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-2.5 @min-[26rem]:grid-cols-2">
                <label className="grid min-w-0 gap-1">
                  <span className="text-sm font-medium">Start time</span>
                  <input className="input min-h-11 min-w-0 tabular-nums" type="time" required value={block.startTime}
                    onChange={event => updateBlock(index, { startTime: event.target.value })} />
                </label>
                <label className="grid min-w-0 gap-1">
                  <span className="flex flex-wrap items-center justify-between gap-x-2 text-sm font-medium">
                    End time
                    {nextDay && <span className="rounded-full bg-[var(--active)] px-2 py-0.5 text-xs text-[var(--primary)]">Next day</span>}
                  </span>
                  <input className="input min-h-11 min-w-0 tabular-nums" type="time" required value={block.endTime}
                    onChange={event => updateBlock(index, { endTime: event.target.value })} />
                </label>
              </div>
              <label className="grid min-w-0 gap-1 text-sm @min-[42rem]:pb-2.5">Rate (VND/hour)
                <input className="input min-h-11 min-w-0 tabular-nums" inputMode="numeric" required
                  value={block.ratePerHourVnd ? rateFormat.format(Number(block.ratePerHourVnd)) : ""}
                  onChange={event => {
                    const digits = event.target.value.replace(/,/g, "")
                    if (/^\d*$/.test(digits) && Number.isSafeInteger(Number(digits))) updateBlock(index, { ratePerHourVnd: digits })
                  }} />
              </label>
            </div>
            {blocks.length > 1 && <button type="button" className="btn-ghost justify-self-start" aria-label={`Remove period ${index + 1}`}
              onClick={() => setBlocks(current => current.filter((_, position) => position !== index))}>Remove period</button>}
          </fieldset>
        })}
        <button type="button" className="btn-outline justify-self-start" onClick={addBlock}>Add rate period</button>
      </div>
      {error && <p role="alert" className={`${noticeClass} text-[var(--badge-danger-strong)]`}>{error}</p>}
      <div className="flex flex-wrap gap-2">
        <button type="submit" className="btn-primary" disabled={busy || saving}>{saving ? "Saving…" : "Save changes"}</button>
        <button type="button" className="btn-outline" onClick={onCancel}>Cancel</button>
      </div>
    </fieldset>
  </form>
}

export function ParkingRates({ siteId, siteName }: { siteId: string; siteName: string }) {
  const [vehicleType, setVehicleType] = useState<TariffVehicleType>("CAR")
  const [tariffs, setTariffs] = useState<SiteTariff[]>()
  const [attempt, setAttempt] = useState(0)
  const [loading, setLoading] = useState(true)
  const [loadError, setLoadError] = useState("")
  const [requiresRefresh, setRequiresRefresh] = useState(false)
  const [savedMessage, setSavedMessage] = useState("")
  const [saving, setSaving] = useState(false)
  const [editing, setEditing] = useState(false)
  const [history, setHistory] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    siteTariffsApi.list(siteId, controller.signal).then(
      data => {
        if (controller.signal.aborted) return
        setTariffs(data.tariffs)
        setRequiresRefresh(false)
        setLoading(false)
      },
      error => {
        if (controller.signal.aborted) return
        setLoadError(errorMessage(error))
        setLoading(false)
      },
    )
    return () => controller.abort()
  }, [siteId, attempt])

  function refresh() {
    setLoading(true)
    setLoadError("")
    setAttempt(value => value + 1)
  }

  const tariff = tariffs?.find(item => item.vehicleType === vehicleType)
  const active = tariff?.activeRevision

  return <section aria-labelledby="owner-parking-rates-heading" className="grid min-w-0 gap-4 rounded-xl border border-[var(--border)] bg-[var(--card)] p-4 sm:p-5">
    <div className="flex flex-wrap items-start justify-between gap-3">
      <div className="min-w-0">
        <h2 id="owner-parking-rates-heading" className="text-lg font-semibold">Parking Rates</h2>
        <p className="break-words text-sm text-[var(--muted)]">{siteName}</p>
      </div>
      <button className="btn-outline" type="button" disabled={loading || saving} onClick={refresh}>{loadError ? "Retry rates" : "Refresh rates"}</button>
    </div>
    {loading && <p role="status" className="text-sm">Loading parking rates…</p>}
    {loadError && <p role="alert" className={`${noticeClass} text-[var(--badge-danger-strong)]`}>{loadError}</p>}
    {savedMessage && <p role="status" className={`${noticeClass} text-[var(--primary)]`}>{savedMessage}</p>}
    {tariffs && <>
      <div className="flex flex-wrap items-end gap-2">
        <label className="grid min-w-0 gap-1 text-sm">Vehicle type
          <RoundedSelect className="input min-w-0" value={vehicleType} disabled={editing} onChange={event => {
            setVehicleType(event.target.value as TariffVehicleType)
            setSavedMessage("")
          }}>
            {tariffVehicleTypes.map(type => <option key={type} value={type}>{vehicleLabels[type]}</option>)}
          </RoundedSelect>
        </label>
        {!editing && <button className="btn-primary" type="button" disabled={loading || requiresRefresh || Boolean(loadError)} onClick={() => { setSavedMessage(""); setEditing(true) }}>
          {tariff ? "Edit tariff" : "Create tariff"}
        </button>}
        <button className="btn-outline" type="button" aria-expanded={history} aria-controls={history ? "owner-rate-history" : undefined}
          onClick={() => setHistory(value => !value)}>{history ? "Hide history" : "View history"}</button>
      </div>
      <div className="grid min-w-0 gap-3 lg:grid-cols-2">
        <div className={noticeClass}>
          <h3 className={`mb-2 ${headingClass} text-[var(--primary)]`}>Active</h3>
          {active ? <RevisionDetails revision={active} />
            : <p className="text-[var(--muted)]">No rate is currently in effect for this vehicle type.</p>}
        </div>
        <div className={noticeClass}>
          <h3 className={`mb-2 ${headingClass}`}>Scheduled</h3>
          {tariff?.scheduledRevisions.length
            ? <div className="grid gap-3 divide-y divide-[var(--border)]">{tariff.scheduledRevisions.map(revision =>
              <div key={revision.revisionId} className="pb-2 last:pb-0"><RevisionDetails revision={revision} /></div>)}</div>
            : <p className="text-[var(--muted)]">No upcoming rate changes.</p>}
        </div>
      </div>
      {editing && <RateForm tariff={tariff} busy={loading || requiresRefresh || Boolean(loadError)} saving={saving} onCancel={() => setEditing(false)}
        onSave={async input => {
          setSaving(true)
          try {
            const result = await siteTariffsApi.save(siteId, vehicleType, input)
            setSavedMessage(result.isScheduled
              ? `Tariff scheduled for ${dateFormat.format(new Date(result.revision.effectiveFrom))} (Vietnam time).`
              : "Tariff saved and now in effect.")
            setEditing(false)
            refresh()
          } catch (error) {
            if (error instanceof TariffSaveNeedsRefresh) setRequiresRefresh(true)
            throw error
          } finally {
            setSaving(false)
          }
        }} />}
      {history && <TariffHistory key={`${vehicleType}-${attempt}`} siteId={siteId} vehicleType={vehicleType} />}
    </>}
  </section>
}
