import { useEffect, useMemo, useState, type FormEvent } from "react"
import type { OwnReservation } from "../../../lib/reservationsApi"
import { reservationsApi } from "../../../lib/reservationsApi"
import { getSessionGeneration } from "../../../lib/authApi"
import { formatStatus } from "../../../lib/formatStatus"
import { reportedIssuesApi, type ReportedIssue, type ReportedIssueType } from "../../../lib/supportTicketsApi"

const issueDate = new Intl.DateTimeFormat("en-US", { dateStyle: "medium", timeStyle: "short" })

interface ReportedIssuesProps {
  generation: number
  reporterName: string
  reporterPhone: string
}

export function ReportedIssues({ generation, reporterName, reporterPhone }: ReportedIssuesProps) {
  const [bookings, setBookings] = useState<OwnReservation[]>([])
  const [issues, setIssues] = useState<ReportedIssue[]>([])
  const [loading, setLoading] = useState(true)
  const [bookingsLoading, setBookingsLoading] = useState(true)
  const [error, setError] = useState("")
  const [bookingError, setBookingError] = useState("")
  const [submitError, setSubmitError] = useState("")
  const [form, setForm] = useState({
    siteId: "",
    reporterName,
    reporterPhone,
    issueType: "LOST_VEHICLE_CARD" as ReportedIssueType,
    description: "",
  })
  const [submitting, setSubmitting] = useState(false)
  const [deletingId, setDeletingId] = useState<string | null>(null)
  const [busyDeleteId, setBusyDeleteId] = useState<string | null>(null)
  const [sent, setSent] = useState(false)

  const currentSession = () => generation === getSessionGeneration()
  const sites = useMemo(() => {
    const byId = new Map<string, { id: string; name: string }>()
    for (const booking of bookings) {
      if (!byId.has(booking.siteId)) {
        byId.set(booking.siteId, { id: booking.siteId, name: booking.siteName || booking.siteId })
      }
    }
    return [...byId.values()]
  }, [bookings])

  async function refreshIssues() {
    setLoading(true)
    setError("")
    try {
      const result = await reportedIssuesApi.listMine()
      if (currentSession()) setIssues(result)
    } catch (failure) {
      if (currentSession()) setError(failure instanceof Error ? failure.message : "Could not load your reports.")
    } finally {
      if (currentSession()) setLoading(false)
    }
  }

  useEffect(() => {
    let active = true
    void refreshIssues()
    void reservationsApi.historyPage(30).then((result) => {
      if (active && currentSession()) setBookings(result)
    }).catch((failure: unknown) => {
      if (active && currentSession()) {
        setBookingError(failure instanceof Error ? failure.message : "Could not load your parking sites.")
      }
    }).finally(() => {
      if (active && currentSession()) setBookingsLoading(false)
    })
    return () => { active = false }
  }, [generation])

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!form.siteId || submitting || !currentSession()) return

    setSubmitting(true)
    setSubmitError("")
    setSent(false)
    try {
      const created = await reportedIssuesApi.create({
        ...form,
        reporterName: form.reporterName.trim(),
        reporterPhone: form.reporterPhone.trim(),
        description: form.description.trim(),
      })
      if (!currentSession()) return
      setIssues((current) => [created, ...current.filter((issue) => issue.id !== created.id)])
      setForm((current) => ({ ...current, description: "" }))
      setSent(true)
    } catch (failure) {
      if (currentSession()) {
        setSubmitError(failure instanceof Error ? failure.message : "Could not submit the report.")
      }
    } finally {
      if (currentSession()) setSubmitting(false)
    }
  }

  async function hideIssue(issueId: string) {
    if (busyDeleteId || !currentSession()) return
    setBusyDeleteId(issueId)
    setError("")
    try {
      await reportedIssuesApi.hideMine(issueId)
      if (currentSession()) {
        setIssues((current) => current.filter((issue) => issue.id !== issueId))
        setDeletingId(null)
      }
    } catch (failure) {
      if (currentSession()) setError(failure instanceof Error ? failure.message : "Could not delete the report.")
    } finally {
      if (currentSession()) setBusyDeleteId(null)
    }
  }

  const canSubmit = Boolean(
    form.siteId &&
    form.reporterName.trim() &&
    form.reporterPhone.trim() &&
    form.description.trim().length >= 5 &&
    !submitting,
  )

  return (
    <div className="grid gap-6 lg:grid-cols-2">
      <form className="driver-support-form" onSubmit={submit}>
        <h2>Report a parking issue</h2>
        <p>Tell the parking team what happened. Your report will be routed to the selected site.</p>
        {sent && <div role="status" className="driver-support-success">Report submitted. You can track it below.</div>}
        {submitError && <p role="alert">{submitError}</p>}

        <label htmlFor="reported-issue-site">Parking site <span className="required-mark" aria-hidden="true">*</span></label>
        <select
          id="reported-issue-site"
          className="input"
          value={form.siteId}
          onChange={(event) => setForm((current) => ({ ...current, siteId: event.target.value }))}
          disabled={submitting || !sites.length}
          required
        >
          <option value="" disabled>Select a site from your bookings</option>
          {sites.map((site) => <option key={site.id} value={site.id}>{site.name}</option>)}
        </select>
        {bookingError && <p role="alert">{bookingError}</p>}
        {!bookingError && !sites.length && !bookingsLoading && <p role="status">A site from your booking history is required to route a report to its assigned Operator.</p>}

        <label htmlFor="reported-issue-name">Full name <span className="required-mark" aria-hidden="true">*</span></label>
        <input
          id="reported-issue-name"
          className="input"
          autoComplete="name"
          maxLength={255}
          value={form.reporterName}
          onChange={(event) => setForm((current) => ({ ...current, reporterName: event.target.value }))}
          disabled={submitting}
          required
        />

        <label htmlFor="reported-issue-phone">Phone number <span className="required-mark" aria-hidden="true">*</span></label>
        <input
          id="reported-issue-phone"
          className="input"
          type="tel"
          autoComplete="tel"
          maxLength={32}
          value={form.reporterPhone}
          onChange={(event) => setForm((current) => ({ ...current, reporterPhone: event.target.value }))}
          disabled={submitting}
          required
        />

        <label htmlFor="reported-issue-type">Issue <span className="required-mark" aria-hidden="true">*</span></label>
        <select
          id="reported-issue-type"
          className="input"
          value={form.issueType}
          onChange={(event) => setForm((current) => ({ ...current, issueType: event.target.value as ReportedIssueType }))}
          disabled={submitting}
          required
        >
          <option value="LOST_VEHICLE_CARD">Lost vehicle card</option>
          <option value="COMPLAINT">Complaint</option>
          <option value="OTHER">Other</option>
        </select>

        <label htmlFor="reported-issue-description">Details <span className="required-mark" aria-hidden="true">*</span></label>
        <textarea
          id="reported-issue-description"
          className="input"
          rows={5}
          minLength={5}
          maxLength={4000}
          value={form.description}
          onChange={(event) => setForm((current) => ({ ...current, description: event.target.value }))}
          disabled={submitting}
          required
        />
        <button type="submit" className="btn-primary" disabled={!canSubmit}>
          {submitting ? "Submitting…" : "Submit report"}
        </button>
      </form>

      <section className="driver-ticket-history" aria-labelledby="reported-issue-history-title">
        <div className="driver-ticket-history-header">
          <div>
            <h2 id="reported-issue-history-title">Your reports</h2>
            <p>View the status of issues you have reported.</p>
          </div>
          <button type="button" className="btn-outline" disabled={loading} onClick={() => void refreshIssues()}>Refresh</button>
        </div>
        {loading && <p role="status">Loading reports…</p>}
        {error && <p role="alert">{error}</p>}
        {!loading && !error && !issues.length && <div className="driver-ticket-empty" role="status">No reports yet.</div>}
        {issues.length > 0 && (
          <div className="driver-ticket-list">
            {issues.map((issue) => (
              <article key={issue.id} className="driver-ticket-card">
                <div className="driver-ticket-card-head">
                  <div>
                    <h3>{formatStatus(issue.issueType)}</h3>
                    <p>{issueDate.format(new Date(issue.createdAt))}</p>
                  </div>
                  <span className="ticket-decision">{formatStatus(issue.status)}</span>
                </div>
                <p className="driver-ticket-inquiry">{issue.description}</p>
                {issue.status === "RESOLVED" && issue.resolvedByName && (
                  <p className="text-sm text-[var(--muted)]">Resolved by {issue.resolvedByName}</p>
                )}
                {deletingId === issue.id ? (
                  <div className="flex flex-wrap gap-2">
                    <button type="button" className="btn-primary" disabled={busyDeleteId !== null} onClick={() => void hideIssue(issue.id)}>
                      {busyDeleteId === issue.id ? "Deleting…" : "Confirm delete"}
                    </button>
                    <button type="button" className="btn-outline" disabled={busyDeleteId !== null} onClick={() => setDeletingId(null)}>Cancel</button>
                  </div>
                ) : (
                  <button type="button" className="btn-outline" disabled={busyDeleteId !== null} onClick={() => setDeletingId(issue.id)}>Delete</button>
                )}
              </article>
            ))}
          </div>
        )}
      </section>
    </div>
  )
}
