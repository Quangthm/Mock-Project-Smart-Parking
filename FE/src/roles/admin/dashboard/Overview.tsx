import { useEffect, useRef, useState, useSyncExternalStore } from "react"

import { auditApi, auditErrorMessage, type AuditEvent, type AuditPage } from "../audit-log/auditApi"
import { getSessionGeneration, subscribeAuthSession } from "../../../lib/authApi"
import { usersApi } from "../../../lib/usersApi"
import { ownerApi } from "../../../lib/ownerApi"
import { getAdminFacilityDirectory, type AdminFacilityDirectory } from "../../../lib/adminPolicyApi"
import { Badge } from "../../../components/ui/Badge"
import { Button } from "../../../components/ui/Button"
import { PageHeader } from "../../../components/ui/PageHeader"

import {
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  ResponsiveContainer,
  BarChart,
  Bar,
  Cell,
} from "recharts"

import { UntitledIcon } from "../../../components/icon/UntitledIcon"

export function Overview({ onOpenAudit }: { onOpenAudit: () => void }) {
  const auditGeneration = useSyncExternalStore(subscribeAuthSession, getSessionGeneration)
  const [userStats, setUserStats] = useState<{
    total: number
    drivers: number
    owners: number
    operators: number
  } | null>(null)
  const [userStatsLoading, setUserStatsLoading] = useState(true)
  const [userStatsError, setUserStatsError] = useState("")
  const [userStatsReload, setUserStatsReload] = useState(0)
  const [pendingApps, setPendingApps] = useState<number | null>(null)
  const [applicationsError, setApplicationsError] = useState("")
  const [applicationsReload, setApplicationsReload] = useState(0)
  const [facilitySites, setFacilitySites] = useState<AdminFacilityDirectory["sites"] | null>(null)
  const [facilitiesError, setFacilitiesError] = useState(false)
  const [facilitiesReload, setFacilitiesReload] = useState(0)
  const facilityRequest = useRef<Promise<AdminFacilityDirectory> | null>(null)

  useEffect(() => {
    let current = true
    setFacilitiesError(false)

    // The development Strict Mode effect replay shares this in-flight request.
    facilityRequest.current ??= getAdminFacilityDirectory().finally(() => { facilityRequest.current = null })
    facilityRequest.current.then(directory => {
      if (current) setFacilitySites(directory.sites)
    }).catch(() => {
      if (current) setFacilitiesError(true)
    })

    return () => { current = false }
  }, [facilitiesReload])

  useEffect(() => {
    let current = true
    setPendingApps(null)
    setApplicationsError("")
    ownerApi.list().then(applications => {
      if (current) setPendingApps(applications.filter(application => application.status === "pending").length)
    }).catch(error => {
      if (current) setApplicationsError(error instanceof Error ? error.message : "Cannot load applications.")
    })
    return () => { current = false }
  }, [applicationsReload])

  useEffect(() => {
    let current = true
    const query = (role: string) =>
      usersApi.list({ search: "", role, status: "", page: 1 })

    setUserStatsLoading(true)
    setUserStats(null)
    setUserStatsError("")
    Promise.all([query(""), query("driver"), query("owner"), query("operator")])
      .then(([all, drivers, owners, operators]) => {
        if (!current) return
        const totals = [all.total, drivers.total, owners.total, operators.total]
        if (totals.some((value) => !Number.isInteger(value) || value < 0)) {
          throw new Error("Invalid user count response.")
        }
        setUserStats({
          total: all.total,
          drivers: drivers.total,
          owners: owners.total,
          operators: operators.total,
        })
      })
      .catch((error) => {
        if (!current) return
        setUserStats(null)
        setUserStatsError(
          error instanceof Error ? error.message : "Cannot load user counts.",
        )
      })
      .finally(() => {
        if (current) setUserStatsLoading(false)
      })

    return () => {
      current = false
    }
  }, [userStatsReload])

  const activeFacilities = facilitySites?.filter(site => site.isActive).length

  const userRoleData = [
    {
      role: "Drivers",
      count: userStats?.drivers ?? 0,
      color: "var(--accent)",
    },

    {
      role: "Owners",
      count: userStats?.owners ?? 0,
      color: "var(--reserved)",
    },

    {
      role: "Operators",
      count: userStats?.operators ?? 0,
      color: "var(--maintenance)",
    },
  ]

  return (
    <div className="management-dashboard" style={{ display: "flex", flexDirection: "column", gap: "1.25rem" }}>
      <PageHeader title="Admin Overview" />
      {/* Top KPI row - Enterprise cards without aggressive gradients */}
      <div className="admin-kpi-strip">
        {[
          {
            label: "Total Registered Users",
            value: userStatsLoading ? "Loading…" : userStats?.total ?? "—",
            sub: userStatsLoading
              ? "Loading account counts"
              : userStatsError
                ? "Cannot load account counts"
                : `${userStats?.drivers} drivers · ${userStats?.owners} owners · ${userStats?.operators} operators`,
            icon: "users",
            badge: "Accounts",
            retry: !!userStatsError,
          },

          {
            label: "Active Facilities",
            value: activeFacilities ?? "—",
            sub: facilitiesError
              ? "Could not load facility count"
              : facilitySites ? "Active sites across the platform" : "Loading facilities…",
            icon: "building",
            badge: "Facilities",
          },

          {
            label: "Pending Applications",
            value: pendingApps ?? "—",
            sub:
              applicationsError ? "Cannot load applications" : pendingApps === null ? "Loading applications…" : pendingApps > 0
                ? "Requires administrative review"
                : "All applications reviewed",
            icon: "clipboard",
            badge: pendingApps === null ? "Applications" : pendingApps > 0 ? "Action required" : "Up to date",
            alert: pendingApps !== null && pendingApps > 0,
            retry: !!applicationsError,
          },
        ].map((k) => (
          <div
            key={k.label}
            className="admin-kpi"
            style={{
              padding: "1.15rem",
              display: "flex",
              flexDirection: "column",
              justifyContent: "space-between",
            }}
          >
            <div
              style={{
                display: "flex",
                justifyContent: "space-between",
                alignItems: "center",
                marginBottom: "0.6rem",
              }}
            >
              <span
                style={{
                  fontSize: "0.875rem",
                  fontWeight: 500,
                  color: "var(--muted)",
                }}
              >
                {k.label}
              </span>
              {k.alert && <span
                style={{
                  fontSize: "0.8rem",
                  padding: "0.15rem 0.5rem",
                  borderRadius: "4px",
                  background: "var(--status-occupied-bg)",
                  color: "var(--occupied)",
                  fontWeight: 600,
                }}
              >
                {k.badge}
              </span>}
            </div>
            <div
              style={{
                fontFamily: "Be Vietnam Pro",
                fontWeight: 700,
                fontSize: "1.65rem",
                color: "var(--fg)",
                lineHeight: 1.2,
                marginBottom: "0.35rem",
              }}
            >
              {k.value}
            </div>
            <div
              style={{
                  fontSize: "0.875rem",
                  color: k.alert ? "var(--occupied)" : "var(--muted)",
                display: "flex",
                alignItems: "center",
                gap: "0.35rem",
              }}
            >
              <UntitledIcon name={k.icon} size={13} />
              <span>{k.sub}</span>
              {k.retry && (
                <button
                  type="button"
                  onClick={() => k.label === "Pending Applications" ? setApplicationsReload(value => value + 1) : setUserStatsReload(value => value + 1)}
                  style={{ color: "var(--primary)", textDecoration: "underline" }}
                >
                  Retry
                </button>
              )}
            </div>
          </div>
        ))}
      </div>

      <div className="admin-overview-details grid items-start gap-5">
        <div className="grid min-w-0 gap-5">
          <div className="card" style={{ padding: "1.25rem" }}>
            <div
              style={{
                display: "flex",
                justifyContent: "space-between",
                alignItems: "center",
                marginBottom: "0.85rem",
              }}
            >
              <div>
                <h3
                  style={{
                    fontFamily: "Be Vietnam Pro",
                    fontWeight: 700,
                    fontSize: "0.95rem",
                    color: "var(--fg)",
                    margin: 0,
                  }}
                >
                  Parking Facilities Operational Summary
                </h3>
                <p
                  style={{
                    margin: "0.2rem 0 0",
                    fontSize: "0.75rem",
                    color: "var(--muted)",
                  }}
                >
                  Facility directory and site status
                </p>
              </div>
              {facilitySites && <Badge tone="primary" className="shrink-0">{facilitySites.length} total</Badge>}
            </div>

            {facilitiesError ? (
              <div className="flex flex-wrap items-center justify-between gap-3">
                <p role="alert" className="text-[var(--occupied)]">Could not load facilities.</p>
                <Button variant="outline" type="button" onClick={() => setFacilitiesReload(value => value + 1)}>
                  Retry
                </Button>
              </div>
            ) : facilitySites === null ? (
              <p role="status" className="text-[var(--muted)]">Loading facilities…</p>
            ) : facilitySites.length === 0 ? (
              <p className="text-[var(--muted)]">No parking facilities found.</p>
            ) : (
              <ul aria-label="Parking facilities" className="m-0 max-h-80 list-none divide-y divide-[var(--border)] overflow-y-auto p-0">
                {facilitySites.map(site => (
                  <li key={site.id} className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 py-3">
                    <div className="min-w-0 flex-1 basis-36 break-words">
                      <div className="font-semibold text-[var(--fg)]">{site.name}</div>
                      <div className="text-sm text-[var(--muted)]">{site.code}</div>
                    </div>
                    <Badge tone={site.isActive ? "success" : "muted"} className="capitalize">
                      {site.status.toLowerCase().replaceAll("_", " ")}
                    </Badge>
                  </li>
                ))}
              </ul>
            )}
          </div>
          <div
            className="card"
            style={{
              padding: "1.25rem",
              display: "flex",
              flexDirection: "column",
              justifyContent: "space-between",
            }}
          >
            <div>
              <h3
                style={{
                  fontFamily: "Be Vietnam Pro",
                  fontWeight: 700,
                  fontSize: "0.95rem",
                  color: "var(--fg)",
                  margin: 0,
                }}
              >
                User Account Distribution
              </h3>
              <p
                style={{
                  margin: "0.2rem 0 0.75rem",
                  fontSize: "0.75rem",
                  color: "var(--muted)",
                }}
              >
                Platform roles breakdown
              </p>
            </div>
            {userStats ? (
              <>
                <ResponsiveContainer width="100%" height={150}>
                  <BarChart data={userRoleData} barSize={28}>
                    <XAxis
                      dataKey="role"
                      tick={{ fontSize: 13, fill: "var(--muted)" }}
                      tickLine={false}
                      axisLine={{ stroke: "var(--border)" }}
                    />
                    <YAxis
                      tick={{ fontSize: 13, fill: "var(--muted)" }}
                      allowDecimals={false}
                      tickLine={false}
                      axisLine={{ stroke: "var(--border)" }}
                    />
                    <Tooltip
                      contentStyle={{
                        background: "var(--card)",
                        border: "1px solid var(--border)",
                        borderRadius: "12px",
                        fontSize: "0.8rem",
                        color: "var(--fg)",
                      }}
                      labelStyle={{ color: "var(--fg)", fontWeight: 700 }}
                      itemStyle={{ color: "var(--fg)", fontWeight: 600 }}
                      cursor={{ fill: "var(--border)", fillOpacity: 0.22 }}
                    />
                    <Bar dataKey="count" name="Users" radius={[4, 4, 0, 0]}>
                      {userRoleData.map((entry, i) => (
                        <Cell key={i} fill={entry.color} />
                      ))}
                    </Bar>
                  </BarChart>
                </ResponsiveContainer>
                <div
                  style={{
                    display: "flex",
                    gap: "0.875rem",
                    marginTop: "0.75rem",
                    justifyContent: "center",
                    borderTop: "1px solid var(--border)",
                    paddingTop: "0.6rem",
                  }}
                >
                  {userRoleData.map((r) => (
                    <div
                      key={r.role}
                      style={{
                        display: "flex",
                        alignItems: "center",
                        gap: "0.35rem",
                        fontSize: "0.875rem",
                      }}
                    >
                      <div
                        style={{
                          width: 8,
                          height: 8,
                          borderRadius: "2px",
                          background: r.color,
                        }}
                      />
                      <span style={{ color: "var(--muted)" }}>
                        {r.role}:{" "}
                        <strong style={{ color: "var(--fg)" }}>{r.count}</strong>
                      </span>
                    </div>
                  ))}
                </div>
              </>
            ) : (
              <div
                role="status"
                style={{ color: "var(--muted)", fontSize: "0.82rem", padding: "2rem 0" }}
              >
                {userStatsLoading ? "Loading user distribution…" : "User distribution is unavailable."}
              </div>
            )}
          </div>
        </div>
        <RecentAuditActivity key={auditGeneration} onOpenAudit={onOpenAudit} />
      </div>
    </div>
  )
}

const auditDateTime = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" })

function RecentAuditActivity({ onOpenAudit }: { onOpenAudit: () => void }) {
  const [events, setEvents] = useState<AuditEvent[] | null>(null)
  const [error, setError] = useState("")
  const [reload, setReload] = useState(0)
  const request = useRef<Promise<AuditPage> | null>(null)

  useEffect(() => {
    let current = true
    setError("")
    request.current ??= auditApi.list({}, 1).finally(() => { request.current = null })
    request.current.then(page => {
      if (current) setEvents(page.items.slice(0, 5))
    }).catch(reason => {
      if (current) setError(auditErrorMessage(reason))
    })
    return () => { current = false }
  }, [reload])

  return (
    <section aria-labelledby="recent-audit-heading" className="card min-w-0">
      <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[var(--border)] pb-4">
        <h3 id="recent-audit-heading" className="font-semibold text-[var(--fg)]">Recent Audit Activity</h3>
        <Button type="button" variant="outline" onClick={onOpenAudit}>View audit log</Button>
      </div>
      {error ? (
        <div className="mt-4 flex flex-wrap items-center justify-between gap-3">
          <p role="alert" className="m-0 text-[var(--occupied)]">{error}</p>
          <Button type="button" variant="outline" onClick={() => setReload(value => value + 1)}>Retry</Button>
        </div>
      ) : events === null ? (
        <p role="status" className="mb-0 mt-4 text-[var(--muted)]">Loading audit events…</p>
      ) : events.length === 0 ? (
        <p className="mb-0 mt-4 text-[var(--muted)]">No audit events have been recorded yet.</p>
      ) : (
        <ol className="m-0 list-none divide-y divide-[var(--border)] p-0">
          {events.map(event => (
            <li key={event.id} className="flex flex-wrap items-start justify-between gap-x-3 gap-y-1 py-3">
              <div className="min-w-0 flex-1 basis-40">
                <div className="break-words font-semibold text-[var(--fg)]">{event.action}</div>
                <div className="mt-1 flex flex-wrap items-center gap-x-2 gap-y-1 text-sm text-[var(--muted)]">
                  <Badge>{event.actorRole}</Badge>
                  <span className="break-all">{event.originatingService}</span>
                </div>
              </div>
              <time className="text-sm tabular-nums text-[var(--muted)]" dateTime={event.occurredAt}>
                {auditDateTime.format(new Date(event.occurredAt))}
              </time>
            </li>
          ))}
        </ol>
      )}
    </section>
  )
}
