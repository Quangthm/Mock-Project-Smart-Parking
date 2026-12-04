import { request } from "./authApi"
import type { Role } from "./types"

export type UserActionCode = "LOCK_USER" | "UNLOCK_USER" | "DISABLE_USER" | "RE_ENABLE_USER"

export type AccountActionCode = "DISABLE_ACCOUNT" | "RE_ENABLE_ACCOUNT"

export interface ManagedAccount {
  id: string
  role: Role | string
  roleCode: string
  status: string
  tenantId?: string | null
  siteId?: string | null
  isAdminDisabled: boolean
  adminDisabledAt?: string | null
  adminDisabledReason?: string | null
  createdAt?: string | null
}

export interface ManagedUser {
  id: string
  fullName: string
  email?: string
  phone?: string
  roles: Role[]
  status:
    | "active"
    | "locked"
    | "disabled"
    | "pendingVerification"
    | "pendingApproval"
    | "rejected"
  createdAt?: string
  lockedUntil?: string
  isAdminLocked: boolean
  adminLockedAt?: string | null
  adminLockedReason?: string | null
  isAdminDisabled: boolean
  adminDisabledAt?: string | null
  adminDisabledReason?: string | null
  isProtectedAdmin: boolean
  accounts: ManagedAccount[]
}

export interface UsersPage { items: ManagedUser[]; total: number; page: number; pageSize: number }

export interface UserDetail {
  user: ManagedUser
  loginActivity: Array<{
    createdAt: string
    expiresAt: string
    isRevoked: boolean
    accountId?: string | null
  }>
}

interface Response<T> { success: boolean; data: T }

const USER_STATUS_PATH = "/status"
const ACCOUNT_STATUS_SEGMENT = "/accounts"

function requireReason(reason: string): string {
  const trimmed = typeof reason === "string" ? reason.trim() : ""
  if (!trimmed) throw new Error("A reason is required before changing access.")
  return trimmed
}

function nextIdempotencyKey(inputKey?: string): string | undefined {
  const key = typeof inputKey === "string" ? inputKey.trim() : ""
  if (key) return key
  return globalThis.crypto?.randomUUID?.()
}

export const usersApi = {
  async list(query: { search: string; role: string; status: string; page: number }): Promise<UsersPage> {
    const params = new URLSearchParams({ page: String(query.page), pageSize: "20" })
    if (query.search.trim()) params.set("search", query.search.trim())
    if (query.role) params.set("role", query.role)
    if (query.status) params.set("status", query.status)
    const r = await request<Response<UsersPage>>(`?${params}`, "GET", undefined, "/api/users")
    if (!r.success || !Array.isArray(r.data?.items)) throw new Error("Invalid user list response.")
    return r.data
  },
  async get(id: string): Promise<UserDetail> {
    const r = await request<Response<UserDetail>>(`/${encodeURIComponent(id)}`, "GET", undefined, "/api/users")
    if (!r.success || !r.data?.user?.id || !Array.isArray(r.data.loginActivity)) throw new Error("Invalid user details response.")
    return r.data
  },
  async setUserStatus(
    id: string,
    input: { action: UserActionCode; reason: string; idempotencyKey?: string },
  ): Promise<ManagedUser> {
    const reason = requireReason(input.reason)
    const body: { action: UserActionCode; reason: string; idempotencyKey?: string } = {
      action: input.action,
      reason,
    }
    const idempotencyKey = nextIdempotencyKey(input.idempotencyKey)
    if (idempotencyKey) body.idempotencyKey = idempotencyKey
    const r = await request<Response<ManagedUser>>(
      `/${encodeURIComponent(id)}${USER_STATUS_PATH}`,
      "PATCH",
      body,
      "/api/users",
    )
    if (!r.success || !r.data?.id) throw new Error("Invalid status response.")
    return r.data
  },
  async setAccountStatus(
    id: string,
    accountId: string,
    input: { action: AccountActionCode; reason: string; idempotencyKey?: string },
  ): Promise<ManagedUser> {
    const reason = requireReason(input.reason)
    const body: { action: AccountActionCode; reason: string; idempotencyKey?: string } = {
      action: input.action,
      reason,
    }
    const idempotencyKey = nextIdempotencyKey(input.idempotencyKey)
    if (idempotencyKey) body.idempotencyKey = idempotencyKey
    const r = await request<Response<ManagedUser>>(
      `/${encodeURIComponent(id)}${ACCOUNT_STATUS_SEGMENT}/${encodeURIComponent(accountId)}${USER_STATUS_PATH}`,
      "PATCH",
      body,
      "/api/users",
    )
    if (!r.success || !r.data?.id) throw new Error("Invalid status response.")
    return r.data
  },
}