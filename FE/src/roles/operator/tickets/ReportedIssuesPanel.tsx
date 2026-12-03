import { useEffect, useState } from "react"
import { formatStatus } from "../../../lib/formatStatus"
import { reportedIssuesApi, type ReportedIssue } from "../../../lib/supportTicketsApi"
import { showUiToast } from "../../../lib/uiToast"

const issueDate = new Intl.DateTimeFormat("en-US", { dateStyle: "medium", timeStyle: "short" })

export function ReportedIssuesPanel({ siteId }: { siteId: string }) {
  const [issues, setIssues] = useState<ReportedIssue[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState("")
  const [busyId, setBusyId] = useState<string | null>(null)
  const [refreshVersion, setRefreshVersion] = useState(0)

  useEffect(() => {
    let active = true
    if (!siteId) {
      setIssues([])
      setError("No assigned parking site is available.")
      setLoading(false)
      return
    }

    setLoading(true)
    setError("")
    void reportedIssuesApi.listForSite(siteId)
      .then((result) => {
        if (active) setIssues(result)
      })
      .catch((failure: unknown) => {
        if (active) setError(failure instanceof Error ? failure.message : "Could not load reported issues.")
      })
      .finally(() => {
        if (active) setLoading(false)
      })
    return () => { active = false }
  }, [siteId, refreshVersion])

  async function resolve(issueId: string) {
    if (!siteId || busyId) return
    setBusyId(issueId)
    setError("")
    try {
      const updated = await reportedIssuesApi.resolve(issueId, siteId)
      setIssues((current) => current.map((issue) => issue.id === updated.id ? updated : issue))
      showUiToast("Issue resolved", "The report has been marked as resolved.")
    } catch (failure) {
      const message = failure instanceof Error ? failure.message : "Could not resolve the report."
      setError(message)
      showUiToast("Report not resolved", message, "error")
    } finally {
      setBusyId(null)
    }
  }

  return (
    <section className="space-y-3" aria-label="Driver reported issues">
      <div className="flex items-center justify-between gap-3">
        <p className="text-sm text-[var(--muted)]">Reports are limited to this assigned parking site.</p>
        <button type="button" className="btn-outline" disabled={loading || !siteId} onClick={() => setRefreshVersion((version) => version + 1)}>Refresh</button>
      </div>
      {loading && <p role="status">Loading reports…</p>}
      {error && <p role="alert">{error}</p>}
      {!loading && !error && !issues.length && <p className="rounded-xl border border-dashed border-[var(--border)] p-6 text-center text-sm text-[var(--muted)]">No driver reports for this site.</p>}
      {issues.map((issue) => (
        <article key={issue.id} className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-4">
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div>
              <h3 className="font-semibold text-[var(--fg)]">{formatStatus(issue.issueType)}</h3>
              <p className="mt-1 text-xs text-[var(--muted)]">
                {issue.reporterName} · <a href={`tel:${issue.reporterPhone}`} className="underline">{issue.reporterPhone}</a>
              </p>
              <p className="mt-1 text-xs text-[var(--muted)]">{issueDate.format(new Date(issue.createdAt))}</p>
            </div>
            <span className="ticket-decision">{formatStatus(issue.status)}</span>
          </div>
          <p className="mt-3 whitespace-pre-wrap text-sm text-[var(--fg)]">{issue.description}</p>
          {issue.status === "RESOLVED" ? (
            <p className="mt-3 text-sm text-[var(--muted)]">
              Resolved by <strong className="text-[var(--fg)]">{issue.resolvedByName || issue.resolvedById}</strong>
            </p>
          ) : (
            <button type="button" className="btn-primary mt-4" disabled={busyId !== null} onClick={() => void resolve(issue.id)}>
              {busyId === issue.id ? "Resolving…" : "Resolved"}
            </button>
          )}
        </article>
      ))}
    </section>
  )
}
