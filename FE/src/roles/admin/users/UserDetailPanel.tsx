import { useEffect, useState } from "react"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { Badge } from "../../../components/ui/Badge"
import { formatStatus } from "../../../lib/formatStatus"
import type { AccountActionCode, ManagedAccount, UserActionCode } from "../../../lib/usersApi"
import type { UsersViewModel } from "./useUsers"

function formatMoment(value?: string | null) {
  if (!value) return "—"
  const parsed = new Date(value)
  return Number.isNaN(parsed.getTime())
    ? "—"
    : parsed.toLocaleString("vi-VN", { dateStyle: "short", timeStyle: "short" })
}

export function UserDetailPanel({ model }: { model: UsersViewModel }) {
  const {
    selectedId, setSelectedId, detailLoading, saving, detailError, notice, managed,
    canManageAccess, admin, detail, applyUserAction, applyAccountAction, retryDetail,
  } = model
  const [reason, setReason] = useState("")

  // Clear the audit reason when the inspected user changes so a reason typed
  // for one user can never be submitted against another user's access change.
  useEffect(() => {
    setReason("")
  }, [selectedId])

  const runUserAction = async (action: UserActionCode) => {
    if (await applyUserAction(action, reason)) setReason("")
  }
  const runAccountAction = async (accountId: string, action: AccountActionCode) => {
    if (await applyAccountAction(accountId, action, reason)) setReason("")
  }

  const isSelf = !!managed && managed.id === admin?.id
  const isProtected = !!managed && (managed.isProtectedAdmin || isSelf)
  const onboardingStatus = managed?.status === "pendingVerification"
    || managed?.status === "pendingApproval"
    || managed?.status === "rejected"
  const accounts: ManagedAccount[] = managed?.accounts ?? []

  return (
        selectedId && (
          <aside
            className="lg:col-span-5 xl:col-span-4"
            aria-busy={detailLoading || saving}
          >
            <div className="card sticky top-20 space-y-4 p-5">
              <div className="flex items-start justify-between border-b border-[var(--border)] pb-3">
                <div>
                  <h2 className="font-['Be_Vietnam_Pro'] text-lg font-bold text-[var(--fg)]">
                    Account Profile
                  </h2>
                  <p className="text-xs text-[var(--muted)]">
                    Security, roles, and session activity
                  </p>
                </div>
                <button
                  type="button"
                  className="rounded p-1 text-[var(--muted)] hover:bg-[var(--bg)] hover:text-[var(--fg)]"
                  onClick={() => setSelectedId(null)}
                  title="Close Detail"
                >
                  <UntitledIcon name="x" size={16} />
                </button>
              </div>

              {detailLoading && (
                <div
                  className="py-8 text-center text-sm text-[var(--muted)]"
                  role="status"
                >
                  Loading account profile...
                </div>
              )}

              {detailError && (
                <div
                  role="alert"
                  className="rounded-lg border border-red-500/30 bg-red-500/10 p-3 text-xs text-red-600"
                >
                  {detailError}
                  {!managed && (
                    <button
                      className="btn-outline ml-2 text-xs"
                      onClick={() => retryDetail()}
                    >
                      Retry
                    </button>
                  )}
                </div>
              )}

              {notice && (
                <div
                  role="status"
                  className="rounded-lg border border-green-500/30 bg-green-500/10 p-3 text-xs text-green-600"
                >
                  {notice}
                </div>
              )}

              {managed && (
                <div className="space-y-4">
                  {/* Basic Info */}
                  <div className="flex items-center gap-3">
                    <span className="flex h-12 w-12 items-center justify-center rounded-full bg-[var(--primary)] text-base font-bold text-white">
                      {managed.fullName?.charAt(0).toUpperCase() || "?"}
                    </span>
                    <div className="min-w-0">
                      <div className="font-bold text-[var(--fg)]">
                        {managed.fullName}
                      </div>
                      <div className="text-xs text-[var(--muted)]">
                        {managed.email || "No email provided"}
                      </div>
                      <div className="text-xs text-[var(--muted)]">
                        {managed.phone || "No phone provided"}
                      </div>
                    </div>
                  </div>

                  {isProtected && (
                    <div className="rounded-lg border border-[var(--border)] bg-[var(--bg)] p-3 text-xs">
                      <div className="flex items-center gap-2 font-semibold text-[var(--fg)]">
                        <UntitledIcon name="shield" size={14} />
                        <span>Protected Admin Account</span>
                      </div>
                      <p className="mt-1 text-[var(--muted)]">
                        {isSelf
                          ? "This is your own administrator account. Access cannot be restricted from here."
                          : "Protected administrator accounts cannot be locked or disabled."}
                      </p>
                    </div>
                  )}

                  {onboardingStatus && (
                    <div className="rounded-lg border border-amber-500/30 bg-amber-500/10 p-3 text-xs text-amber-700 dark:text-amber-400">
                      <div className="flex items-center gap-2 font-semibold">
                        <UntitledIcon name="alert" size={14} />
                        <span>Onboarding not complete</span>
                      </div>
                      <p className="mt-1">
                        {managed.status === "rejected"
                          ? "This account was rejected. Verify or resubmit the account before managing access."
                          : "Verification and approval must complete before access can be managed."}
                      </p>
                    </div>
                  )}

                  {/* Attributes Table */}
                  <div className="rounded-lg border border-[var(--border)] bg-[var(--bg)] p-3 text-xs space-y-2">
                    <div className="flex justify-between">
                      <span className="text-[var(--muted)]">Effective Status</span>
                      <span className="font-semibold capitalize text-[var(--fg)]">
                        {formatStatus(managed.status)}
                      </span>
                    </div>
                    <div className="flex justify-between">
                      <span className="text-[var(--muted)]">
                        Assigned Roles
                      </span>
                      <span className="font-semibold text-[var(--fg)]">
                        {managed.roles.join(", ") || "None"}
                      </span>
                    </div>
                    {managed.createdAt && (
                      <div className="flex justify-between">
                        <span className="text-[var(--muted)]">
                          Registration Date
                        </span>
                        <span className="text-[var(--fg)]">
                          {new Date(managed.createdAt).toLocaleDateString(
                            "vi-VN",
                          )}
                        </span>
                      </div>
                    )}
                    {managed.lockedUntil && (
                      <div className="flex justify-between text-red-600">
                        <span>Auth Lock Until</span>
                        <span>{formatMoment(managed.lockedUntil)}</span>
                      </div>
                    )}
                  </div>

                  {/* Independent user-scope restriction states */}
                  <div className="rounded-lg border border-[var(--border)] bg-[var(--bg)] p-3 text-xs space-y-2">
                    <div className="flex items-center justify-between">
                      <span className="text-[var(--muted)]">Admin Lock</span>
                      <Badge tone={managed.isAdminLocked ? "danger" : "success"}>
                        {managed.isAdminLocked ? "Locked" : "Not locked"}
                      </Badge>
                    </div>
                    {managed.isAdminLocked && (
                      <div className="space-y-1 pl-1 text-[var(--muted)]">
                        <div>At: {formatMoment(managed.adminLockedAt)}</div>
                        <div>Reason: {managed.adminLockedReason || "Not recorded"}</div>
                      </div>
                    )}
                    <div className="flex items-center justify-between border-t border-[var(--border)] pt-2">
                      <span className="text-[var(--muted)]">Admin Disable</span>
                      <Badge tone={managed.isAdminDisabled ? "danger" : "success"}>
                        {managed.isAdminDisabled ? "Disabled" : "Enabled"}
                      </Badge>
                    </div>
                    {managed.isAdminDisabled && (
                      <div className="space-y-1 pl-1 text-[var(--muted)]">
                        <div>At: {formatMoment(managed.adminDisabledAt)}</div>
                        <div>Reason: {managed.adminDisabledReason || "Not recorded"}</div>
                      </div>
                    )}
                    <div className="flex items-center justify-between border-t border-[var(--border)] pt-2">
                      <span className="text-[var(--muted)]">Brute-force Lock</span>
                      <span className="font-semibold text-[var(--fg)]">
                        {managed.lockedUntil ? formatMoment(managed.lockedUntil) : "None"}
                      </span>
                    </div>
                  </div>

                  {/* Access controls */}
                  {canManageAccess && (
                    <div className="space-y-3 border-t border-[var(--border)] pt-3">
                      <div>
                        <label
                          className="mb-1 block text-xs font-semibold text-[var(--fg)]"
                          htmlFor="access-reason"
                        >
                          Reason (required)
                        </label>
                        <textarea
                          id="access-reason"
                          className="input min-h-[70px] w-full text-xs"
                          value={reason}
                          maxLength={500}
                          placeholder="Explain why access is changing. This is stored in the audit trail."
                          onChange={(event) => setReason(event.target.value)}
                          disabled={saving}
                        />
                        <p className="mt-1 text-xs text-[var(--muted)]">
                          A reason is required for every user or account access change.
                        </p>
                      </div>
                      <div className="flex flex-col gap-2">
                        <button
                          type="button"
                          className={`btn-outline w-full justify-center text-xs py-2 ${
                            managed.isAdminLocked
                              ? "border-green-600 text-green-600 hover:bg-green-600 hover:text-white"
                              : "border-amber-600 text-amber-600 hover:bg-amber-600 hover:text-white"
                          }`}
                          disabled={saving || detailLoading}
                          onClick={() => void runUserAction(managed.isAdminLocked ? "UNLOCK_USER" : "LOCK_USER")}
                        >
                          {saving
                            ? "Updating..."
                            : managed.isAdminLocked
                              ? "Unlock User"
                              : "Lock User"}
                        </button>
                        <button
                          type="button"
                          className={`btn-outline w-full justify-center text-xs py-2 ${
                            managed.isAdminDisabled
                              ? "border-green-600 text-green-600 hover:bg-green-600 hover:text-white"
                              : "border-red-600 text-red-600 hover:bg-red-600 hover:text-white"
                          }`}
                          disabled={saving || detailLoading}
                          onClick={() => void runUserAction(managed.isAdminDisabled ? "RE_ENABLE_USER" : "DISABLE_USER")}
                        >
                          {saving
                            ? "Updating..."
                            : managed.isAdminDisabled
                              ? "Re-enable User"
                              : "Disable User"}
                        </button>
                      </div>
                    </div>
                  )}

                  {/* Accounts */}
                  <div className="border-t border-[var(--border)] pt-3 space-y-2">
                    <h3 className="font-semibold text-xs text-[var(--fg)] flex items-center justify-between">
                      <span>Accounts</span>
                      <span className="text-[var(--muted)] font-normal">
                        {accounts.length} records
                      </span>
                    </h3>
                    {accounts.length === 0 && (
                      <p className="text-xs text-[var(--muted)] py-2 text-center">
                        No role accounts recorded.
                      </p>
                    )}
                    <div className="space-y-2">
                      {accounts.map((account) => {
                        const canToggle = canManageAccess
                          && (account.isAdminDisabled || account.status === "active")
                        return (
                          <div
                            key={account.id}
                            className="space-y-2 rounded-lg border border-[var(--border)] bg-[var(--bg)] p-3 text-xs"
                          >
                            <div className="flex items-start justify-between gap-2">
                              <div className="min-w-0">
                                <div className="font-semibold capitalize text-[var(--fg)]">
                                  {account.role || account.roleCode || "Account"}
                                </div>
                                <div className="break-all font-mono text-[var(--muted)]">
                                  Account ID: {account.id}
                                </div>
                              </div>
                              <Badge tone={account.status === "active" ? "success" : "danger"}>
                                {formatStatus(account.status)}
                              </Badge>
                            </div>
                            <div className="flex flex-wrap items-center gap-1">
                              <Badge tone="muted">{account.roleCode || account.role || "ROLE"}</Badge>
                              {account.isAdminDisabled && <Badge tone="danger">Admin Disabled</Badge>}
                            </div>
                            {(account.tenantId || account.siteId) && (
                              <div className="space-y-1 text-[var(--muted)]">
                                {account.tenantId && <div className="break-all">Tenant: {account.tenantId}</div>}
                                {account.siteId && <div className="break-all">Site: {account.siteId}</div>}
                              </div>
                            )}
                            {account.isAdminDisabled && (
                              <div className="space-y-1 text-[var(--muted)]">
                                <div>Disabled at: {formatMoment(account.adminDisabledAt)}</div>
                                <div>Reason: {account.adminDisabledReason || "Not recorded"}</div>
                              </div>
                            )}
                            {canToggle && (
                              <button
                                type="button"
                                className={`btn-outline w-full justify-center text-xs py-1.5 ${
                                  account.isAdminDisabled
                                    ? "border-green-600 text-green-600 hover:bg-green-600 hover:text-white"
                                    : "border-red-600 text-red-600 hover:bg-red-600 hover:text-white"
                                }`}
                                disabled={saving || detailLoading}
                                onClick={() => void runAccountAction(
                                  account.id,
                                  account.isAdminDisabled ? "RE_ENABLE_ACCOUNT" : "DISABLE_ACCOUNT",
                                )}
                              >
                                {account.isAdminDisabled ? "Re-enable Account" : "Disable Account"}
                              </button>
                            )}
                          </div>
                        )
                      })}
                    </div>
                  </div>

                  {/* Recent Login Sessions */}
                  <div className="border-t border-[var(--border)] pt-3 space-y-2">
                    <h3 className="font-semibold text-xs text-[var(--fg)] flex items-center justify-between">
                      <span>Recent Login Sessions</span>
                      <span className="text-[var(--muted)] font-normal">
                        {detail?.loginActivity.length ?? 0} records
                      </span>
                    </h3>

                    <div className="max-h-48 space-y-1.5 overflow-y-auto pr-1">
                      {detail?.loginActivity.map((activity, idx) => {
                        const isRevoked = activity.isRevoked
                        const isExpired =
                          new Date(activity.expiresAt).getTime() <= Date.now()
                        const sessionState = isRevoked
                          ? "Revoked"
                          : isExpired
                            ? "Expired"
                            : "Active"
                        return (
                          <div
                            key={idx}
                            className="flex items-center justify-between gap-2 rounded border border-[var(--border)] bg-[var(--bg)] px-2.5 py-1.5 text-xs"
                          >
                            <div className="min-w-0">
                              <div className="text-[var(--fg)]">
                                {new Date(activity.createdAt).toLocaleString(
                                  "vi-VN",
                                  { dateStyle: "short", timeStyle: "short" },
                                )}
                              </div>
                              <div className="text-xs text-[var(--muted)]">
                                Expires:{" "}
                                {new Date(
                                  activity.expiresAt,
                                ).toLocaleTimeString([], {
                                  hour: "2-digit",
                                  minute: "2-digit",
                                })}
                              </div>
                              {activity.accountId && (
                                <div className="break-all font-mono text-[10px] text-[var(--muted)]">
                                  Account: {activity.accountId}
                                </div>
                              )}
                            </div>
                            <span
                              className={`shrink-0 text-xs font-semibold uppercase px-1.5 py-0.5 rounded ${
                                sessionState === "Active"
                                  ? "bg-green-500/15 text-green-600"
                                  : sessionState === "Revoked"
                                    ? "bg-red-500/15 text-red-600"
                                    : "bg-slate-500/15 text-[var(--muted)]"
                              }`}
                            >
                              {sessionState}
                            </span>
                          </div>
                        )
                      })}
                      {!detail?.loginActivity.length && (
                        <p className="text-xs text-[var(--muted)] py-2 text-center">
                          No login sessions recorded.
                        </p>
                      )}
                    </div>
                  </div>
                </div>
              )}
            </div>
          </aside>
        )
  )
}