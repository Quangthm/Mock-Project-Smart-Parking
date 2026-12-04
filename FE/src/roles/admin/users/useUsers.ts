import { useEffect, useRef, useState } from "react"
import { useApp } from "../../../context/AppContext"
import {
  usersApi,
  type AccountActionCode,
  type UserActionCode,
  type UserDetail,
  type UsersPage,
} from "../../../lib/usersApi"
import { useServerRefresh } from "../../../lib/serverRefresh"

const USER_ACTION_NOTICE: Record<UserActionCode, string> = {
  LOCK_USER: "User locked. Existing sessions have been revoked.",
  UNLOCK_USER: "User unlocked. They can sign in again.",
  DISABLE_USER: "User disabled. Existing sessions have been revoked.",
  RE_ENABLE_USER: "User re-enabled. They can sign in again.",
}

const ACCOUNT_ACTION_NOTICE: Record<AccountActionCode, string> = {
  DISABLE_ACCOUNT: "Account disabled. Its sessions have been revoked.",
  RE_ENABLE_ACCOUNT: "Account re-enabled. It can sign in again.",
}

export function useUsers() {
  const { user: admin } = useApp()
  const [search, setSearch] = useState("")
  const [query, setQuery] = useState({ search: "", role: "", status: "", page: 1 })
  const [page, setPage] = useState<UsersPage | null>(null)
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [detail, setDetail] = useState<UserDetail | null>(null)
  const [loading, setLoading] = useState(false)
  const [detailLoading, setDetailLoading] = useState(false)
  const [saving, setSaving] = useState(false)
  const [error, setError] = useState("")
  const [detailError, setDetailError] = useState("")
  const [notice, setNotice] = useState("")
  const [reload, setReload] = useState(0)
  const [detailReload, setDetailReload] = useState(0)
  const [backgroundRevision, setBackgroundRevision] = useState(0)
  const [refreshing, setRefreshing] = useState(false)
  const appliedBackgroundRevision = useRef(0)
  useServerRefresh(admin?.role === "admin" ? admin.id : undefined, () => {
    if (!saving && !loading && !detailLoading && !refreshing) setBackgroundRevision(value => value + 1)
  })

  useEffect(() => {
    if (admin?.role !== "admin") return
    let current = true
    setLoading(true)
    setError("")
    usersApi.list(query)
      .then((result) => { if (current) setPage(result) })
      .catch((err) => { if (current) setError(err instanceof Error ? err.message : "Cannot load users.") })
      .finally(() => { if (current) setLoading(false) })
    return () => { current = false }
  }, [query, reload, admin?.id, admin?.role])

  useEffect(() => {
    if (admin?.role !== "admin" || backgroundRevision === appliedBackgroundRevision.current || saving) return
    appliedBackgroundRevision.current = backgroundRevision
    let current = true
    setRefreshing(true)
    const requests = [
      usersApi.list(query).then(result => { if (current) setPage(result) }),
      ...(selectedId ? [usersApi.get(selectedId).then(result => { if (current) setDetail(result) })] : []),
    ]
    void Promise.allSettled(requests).finally(() => { if (current) setRefreshing(false) })
    return () => { current = false; setRefreshing(false) }
  }, [backgroundRevision, query, selectedId, reload, detailReload, saving, admin?.id, admin?.role])

  useEffect(() => {
    setDetail(null)
    setDetailError("")
    setNotice("")
    setDetailLoading(false)
    if (!selectedId || admin?.role !== "admin") return
    let current = true
    setDetailLoading(true)
    usersApi.get(selectedId)
      .then((result) => { if (current) setDetail(result) })
      .catch((err) => { if (current) setDetailError(err instanceof Error ? err.message : "Cannot load user details.") })
      .finally(() => { if (current) setDetailLoading(false) })
    return () => { current = false }
  }, [selectedId, detailReload, admin?.id, admin?.role])

  async function applyUserAction(action: UserActionCode, reason: string): Promise<boolean> {
    const target = detail?.user
    if (!target || saving) return false
    const trimmed = reason.trim()
    if (!trimmed) {
      setDetailError("Enter a reason before changing user access.")
      return false
    }
    setSaving(true)
    setDetailError("")
    setNotice("")
    try {
      const updated = await usersApi.setUserStatus(target.id, { action, reason: trimmed })
      const revokesAll = action === "LOCK_USER" || action === "DISABLE_USER"
      setDetail((current) => current?.user.id === updated.id ? {
        user: updated,
        loginActivity: revokesAll
          ? current.loginActivity.map((activity) => ({ ...activity, isRevoked: true }))
          : current.loginActivity,
      } : current)
      setNotice(USER_ACTION_NOTICE[action])
      setDetailReload((value) => value + 1)
      setReload((value) => value + 1)
      return true
    } catch (err) {
      setDetailError(err instanceof Error ? err.message : "Cannot update user access.")
      return false
    } finally {
      setSaving(false)
    }
  }

  async function applyAccountAction(
    accountId: string,
    action: AccountActionCode,
    reason: string,
  ): Promise<boolean> {
    const target = detail?.user
    if (!target || saving) return false
    const trimmed = reason.trim()
    if (!trimmed) {
      setDetailError("Enter a reason before changing account access.")
      return false
    }
    setSaving(true)
    setDetailError("")
    setNotice("")
    try {
      const updated = await usersApi.setAccountStatus(target.id, accountId, { action, reason: trimmed })
      setDetail((current) => current?.user.id === updated.id ? {
        user: updated,
        loginActivity: action === "DISABLE_ACCOUNT"
          ? current.loginActivity.map((activity) =>
              activity.accountId === accountId ? { ...activity, isRevoked: true } : activity)
          : current.loginActivity,
      } : current)
      setNotice(ACCOUNT_ACTION_NOTICE[action])
      setDetailReload((value) => value + 1)
      setReload((value) => value + 1)
      return true
    } catch (err) {
      setDetailError(err instanceof Error ? err.message : "Cannot update account access.")
      return false
    } finally {
      setSaving(false)
    }
  }

  function handleSearchSubmit(e: React.FormEvent) {
    e.preventDefault()
    if (saving) return
    setSelectedId(null)
    setQuery((current) => ({ ...current, search: search.trim(), page: 1 }))
  }

  function handleResetFilters() {
    setSearch("")
    setSelectedId(null)
    setQuery({ search: "", role: "", status: "", page: 1 })
  }

  function setFilter(key: "role" | "status", value: string) {
    setSelectedId(null)
    setQuery((current) => ({ ...current, [key]: value, page: 1 }))
  }

  function setPageNumber(value: number) {
    setSelectedId(null)
    setQuery((current) => ({ ...current, page: value }))
  }

  const managed = detail?.user
  const canManageAccess = !!managed
    && !managed.isProtectedAdmin
    && managed.id !== admin?.id
    && ["active", "locked", "disabled"].includes(managed.status)
  const totalItems = page?.total ?? 0
  const pageSize = page?.pageSize ?? 10
  const currentPage = page?.page ?? query.page
  const totalPages = Math.max(1, Math.ceil(totalItems / pageSize))
  const startIdx = totalItems === 0 ? 0 : (currentPage - 1) * pageSize + 1
  const endIdx = Math.min(totalItems, currentPage * pageSize)

  return {
    admin, search, setSearch, query, page, selectedId, setSelectedId,
    detail, loading, detailLoading, saving, error, detailError, notice,
    retryList: () => setReload((value) => value + 1),
    retryDetail: () => setDetailReload((value) => value + 1),
    applyUserAction, applyAccountAction,
    handleSearchSubmit, handleResetFilters, setFilter, setPageNumber,
    managed, canManageAccess, totalItems, currentPage, totalPages, startIdx, endIdx,
  }
}

export type UsersViewModel = ReturnType<typeof useUsers>