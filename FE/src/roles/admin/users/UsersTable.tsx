import { Badge, type BadgeTone } from "../../../components/ui/Badge"
import type { UsersViewModel } from "./useUsers"
import { formatStatus } from "../../../lib/formatStatus"

const ROLE_TONES: Record<string, BadgeTone> = {
  admin: "danger",
  owner: "warning",
  operator: "purple",
  driver: "primary",
}
const roleTone = (role: string): BadgeTone => ROLE_TONES[role.toLowerCase()] ?? "primary"

const ROLE_LABELS: Record<string, string> = {
  admin: "Admin",
  owner: "Owner",
  operator: "Operator",
  driver: "Driver",
}
const roleLabel = (role: string) => ROLE_LABELS[role.toLowerCase()] ?? "Driver"

const STATUS_TONES: Record<string, BadgeTone> = {
  active: "success",
  locked: "danger",
  disabled: "danger",
  pendingVerification: "warning",
  pending_verification: "warning",
  pendingApproval: "warning",
  pending_approval: "warning",
  rejected: "muted",
}
const statusTone = (status: string): BadgeTone => STATUS_TONES[status] ?? "muted"

const STATUS_LABELS: Record<string, string> = {
  active: "Active",
  locked: "Locked",
  disabled: "Disabled",
  pendingVerification: "Pending Verification",
  pending_verification: "Pending Verification",
  pendingApproval: "Pending Approval",
  pending_approval: "Pending Approval",
  rejected: "Rejected",
}
const statusLabel = (status: string) => STATUS_LABELS[status] ?? formatStatus(status)

export function UsersTable({ model }: { model: UsersViewModel }) {
  const { selectedId, setSelectedId, loading, page, saving, totalItems, currentPage, totalPages, startIdx, endIdx, setPageNumber } = model
  return (
        <div
          className={`${
            selectedId ? "lg:col-span-7 xl:col-span-8" : "lg:col-span-12"
          } flex flex-col space-y-3`}
        >
          <div className="card overflow-hidden p-0" aria-busy={loading}>
            {loading && (
              <div
                className="p-8 text-center text-sm text-[var(--muted)]"
                role="status"
              >
                Loading account records…
              </div>
            )}

            {!loading && page && (
              <div className="overflow-x-auto">
                <table role="table" className="sp-adaptive-table w-full min-w-[620px] text-left text-sm">
                  <thead className="border-b border-[var(--border)] text-sm text-[var(--muted)]">
                    <tr role="row">
                      <th scope="col" role="columnheader" className="px-4 py-3 font-semibold">User</th>
                      <th scope="col" role="columnheader" className="px-4 py-3 font-semibold">Contact</th>
                      <th scope="col" role="columnheader" className="px-4 py-3 font-semibold">Role</th>
                      <th scope="col" role="columnheader" className="px-4 py-3 font-semibold">Status</th>
                      <th scope="col" role="columnheader" className="px-4 py-3 font-semibold text-right">
                        Action
                      </th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[var(--border)]">
                    {page.items.map((account) => {
                      const isSelected = selectedId === account.id
                      
                      return (
                        <tr role="row"
                          key={account.id}
                          className={`transition-colors hover:bg-[var(--bg)]/40 ${
                            isSelected ? "bg-blue-500/5 font-medium" : ""
                          }`}
                        >
                          {/* User info */}
                          <td role="cell" data-label="User" className="px-4 py-3.5">
                            <div className="flex items-center gap-2.5">
                              <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-[var(--primary)]/15 font-['Be_Vietnam_Pro'] text-xs font-bold text-[var(--primary)]">
                                {account.fullName?.charAt(0).toUpperCase() ||
                                  "?"}
                              </span>
                              <div className="min-w-0">
                                <div className="truncate font-semibold text-[var(--fg)]">
                                  {account.fullName}
                                </div>
                                <div className="font-mono text-xs text-[var(--muted)] truncate">
                                  ID: {account.id.slice(0, 8)}...
                                </div>
                              </div>
                            </div>
                          </td>

                          {/* Contact */}
                          <td role="cell" data-label="Contact" className="px-4 py-3.5 text-xs text-[var(--fg)]">
                            <div>{account.email || "—"}</div>
                            <div className="text-[var(--muted)]">
                              {account.phone || "—"}
                            </div>
                          </td>

                          {/* Roles */}
                          <td role="cell" data-label="Role" className="px-4 py-3.5">
                            <div className="flex flex-wrap gap-1">
                              {account.roles.map((r) => {
                                
                                return (
                                  <Badge key={r} tone={roleTone(r)} className="rounded capitalize">
                                    {roleLabel(r)}
                                  </Badge>
                                )
                              })}
                            </div>
                          </td>

                          {/* Status */}
                          <td role="cell" data-label="Status" className="px-4 py-3.5">
                            <Badge tone={statusTone(account.status)} className={account.status === "locked" ? "!text-[var(--badge-danger-strong)]" : account.status === "disabled" ? "!bg-[var(--occupied)]/15 !text-[var(--badge-danger-strong)] ring-1 ring-[var(--occupied)]/40" : ""}>
                              {statusLabel(account.status)}
                            </Badge>
                            {(account.isAdminLocked || account.isAdminDisabled) && (
                              <div className="mt-1 text-[10px] font-semibold uppercase text-[var(--muted)]">
                                {account.isAdminDisabled ? "Admin disabled" : "Admin locked"}
                              </div>
                            )}
                          </td>

                          {/* Action Button */}
                          <td role="cell" data-label="Actions" className="px-4 py-3.5 text-right">
                            <button
                              type="button"
                              className={`btn-outline text-xs px-3 py-1.5 transition-[transform,background-color,border-color] duration-150 motion-safe:active:scale-[0.97] ${
                                isSelected
                                  ? "border-[var(--primary)] bg-[var(--primary)] text-white"
                                  : ""
                              }`}
                              onClick={() => setSelectedId(account.id)}
                            >
                              {isSelected ? "Viewing" : "Details"}
                            </button>
                          </td>
                        </tr>
                      )
                    })}

                    {!page.items.length && (
                      <tr role="row">
                        <td role="cell"
                          colSpan={5}
                          className="py-12 text-center text-sm text-[var(--muted)]"
                        >
                          No accounts matching the search criteria.
                        </td>
                      </tr>
                    )}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          {/* Balanced Pagination Bar */}
          {page && (
            <div className="card flex flex-wrap items-center justify-between gap-3 p-3.5 text-xs">
              {/* Account Count Indicator */}
              <div className="text-[var(--muted)]">
                {totalItems === 0 ? (
                  <span>No records</span>
                ) : (
                  <span>
                    Showing{" "}
                    <strong className="text-[var(--fg)]">{startIdx}</strong>–
                    <strong className="text-[var(--fg)]">{endIdx}</strong> of{" "}
                    <strong className="text-[var(--fg)]">{totalItems}</strong>{" "}
                    accounts
                  </span>
                )}
              </div>

              {/* Page Number & Navigation Controls */}
              <div className="flex flex-wrap items-center gap-2">
                <span className="mr-1 text-[var(--muted)]">
                  Page{" "}
                  <strong className="text-[var(--fg)]">{currentPage}</strong> of{" "}
                  <strong className="text-[var(--fg)]">{totalPages}</strong>
                </span>

                <button
                  type="button"
                  className="btn-outline px-2.5 py-1 text-xs"
                  disabled={currentPage <= 1 || saving}
                  onClick={() => {
                    setPageNumber(1)
                  }}
                  title="First Page"
                >
                  First
                </button>

                <button
                  type="button"
                  className="btn-outline px-2.5 py-1 text-xs"
                  disabled={currentPage <= 1 || saving}
                  onClick={() => {
                    setPageNumber(currentPage - 1)
                  }}
                  title="Previous Page"
                >
                  Previous
                </button>

                <button
                  type="button"
                  className="btn-outline px-2.5 py-1 text-xs"
                  disabled={currentPage >= totalPages || saving}
                  onClick={() => {
                    setPageNumber(currentPage + 1)
                  }}
                  title="Next Page"
                >
                  Next
                </button>

                <button
                  type="button"
                  className="btn-outline px-2.5 py-1 text-xs"
                  disabled={currentPage >= totalPages || saving}
                  onClick={() => {
                    setPageNumber(totalPages)
                  }}
                  title="Last Page"
                >
                  Last
                </button>
              </div>
            </div>
          )}
        </div>

  )
}
