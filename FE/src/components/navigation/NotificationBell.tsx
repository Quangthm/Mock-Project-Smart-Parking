import { useCallback, useEffect, useId, useRef, useState, useSyncExternalStore } from "react"

import { getSessionGeneration, subscribeAuthSession } from "../../lib/authApi"
import { notificationApi } from "../../lib/notificationApi"
import { reservationReminderDetails } from "../../lib/reservationReminders"
import { useReservationReminders } from "./useReservationReminders"

export function NotificationBell({ userId, showBookingReminders = false }: { userId: string; showBookingReminders?: boolean }) {
  const generation = useSyncExternalStore(subscribeAuthSession, getSessionGeneration)
  return <NotificationInbox key={`${userId}:${generation}:${showBookingReminders}`} showBookingReminders={showBookingReminders} />
}

function NotificationInbox({ showBookingReminders }: { showBookingReminders: boolean }) {
  const [open, setOpen] = useState(false)
  const [notifications, setNotifications] = useState<Awaited<ReturnType<typeof notificationApi.list>>>([])
  const [busy, setBusy] = useState(true)
  const [error, setError] = useState("")

  const rootRef = useRef<HTMLDivElement>(null)
  const triggerRef = useRef<HTMLButtonElement>(null)
  const scopeRef = useRef<{ active: boolean; busy: boolean } | null>(null)
  const panelId = useId()

  const { visible: reminders, read: readReminders, markRead: markRemindersRead, refresh: refreshReminders, siteNames } =
    useReservationReminders(showBookingReminders)
  const remoteUnread = notifications.filter((item) => !item.isRead).length
  const unreadReminders = reminders.filter((item) => !readReminders.has(item.id))
  const unread = remoteUnread + unreadReminders.length

  const sync = useCallback(async (markRead?: () => Promise<unknown>) => {
    const scope = scopeRef.current
    if (!scope?.active || scope.busy) return
    scope.busy = true
    setBusy(true)
    setError("")
    try {
      if (markRead) await markRead()
      if (!scope.active) return
      const items = await notificationApi.list()
      if (scope.active) setNotifications(items)
    } catch {
      if (!scope.active) return
      setError(markRead ? "Could not confirm the latest read status. Refresh to check." : "Could not load notifications.")
    } finally {
      scope.busy = false
      if (scope.active) setBusy(false)
    }
  }, [])

  useEffect(() => {
    const scope = { active: true, busy: false }
    scopeRef.current = scope
    void sync()
    const refreshOnReturn = () => {
      if (document.visibilityState === "visible") void sync()
    }
    const closeOnOutside = (event: MouseEvent) => {
      if (!rootRef.current?.contains(event.target as Node)) setOpen(false)
    }
    const closeOnEscape = (event: KeyboardEvent) => {
      if (event.key === "Escape" && rootRef.current?.contains(document.activeElement)) {
        setOpen(false)
        triggerRef.current?.focus()
      }
    }

    document.addEventListener("visibilitychange", refreshOnReturn)
    document.addEventListener("mousedown", closeOnOutside)
    document.addEventListener("keydown", closeOnEscape)

    return () => {
      scope.active = false
      document.removeEventListener("visibilitychange", refreshOnReturn)
      document.removeEventListener("mousedown", closeOnOutside)
      document.removeEventListener("keydown", closeOnEscape)
    }
  }, [sync])

  return (
    <div ref={rootRef} style={{ position: "relative" }}>
      <button
        ref={triggerRef}
        type="button"
        className="notification-trigger"
        onClick={() => {
          if (!open) {
            void sync()
            refreshReminders()
          }
          setOpen(!open)
        }}
        aria-label={`Notifications${unread ? `, ${unread} recent unread` : ""}`}
        aria-expanded={open}
        aria-controls={panelId}
        style={{
          position: "relative",
          background: "var(--card)",
          border: "1px solid var(--border)",
          borderRadius: "var(--radius)",
          width: 44,
          height: 44,
          cursor: "pointer",
          display: "flex",
          alignItems: "center",
          justifyContent: "center",
          color: "var(--fg)",
        }}
      >
        <svg
          width="20"
          height="20"
          viewBox="0 0 24 24"
          fill="none"
          xmlns="http://www.w3.org/2000/svg"
          aria-hidden="true"
        >
          <path
            d="M14 21H10M18 8C18 6.4087 17.3679 4.88258 16.2427 3.75736C15.1174 2.63214 13.5913 2 12 2C10.4087 2 8.8826 2.63214 7.75738 3.75736C6.63216 4.88258 6.00002 6.4087 6.00002 8C6.00002 11.0902 5.22049 13.206 4.34968 14.6054C3.61515 15.7859 3.24788 16.3761 3.26134 16.5408C3.27626 16.7231 3.31488 16.7926 3.46179 16.9016C3.59448 17 4.19261 17 5.38887 17H18.6112C19.8074 17 20.4056 17 20.5382 16.9016C20.6852 16.7926 20.7238 16.7231 20.7387 16.5408C20.7522 16.3761 20.3849 15.7859 19.6504 14.6054C18.7795 13.206 18 11.0902 18 8Z"
            stroke="currentColor"
            strokeWidth="2"
            strokeLinecap="round"
            strokeLinejoin="round"
          />
        </svg>
        {unread > 0 && (
          <span
            className="notification-badge"
            style={{
              position: "absolute",
              top: -5,
              right: -5,
              minWidth: 17,
              height: 17,
              padding: "0 4px",
              borderRadius: 99,
              background: "#ef4444",
              color: "#fff",
              fontSize: 10,
              lineHeight: "17px",
              fontWeight: 700,
            }}
          >
            {unread}
          </span>
        )}
      </button>
        <section
          id={panelId}
          className="notification-pop-in"
          aria-label="Notifications"
          data-open={open}
          aria-hidden={!open}
          inert={!open}
          style={{
            position: "absolute",
            right: 0,
            top: "calc(100% + 0.65rem)",
            width: "min(360px, calc(100vw - 2rem))",
            maxHeight: "min(460px, calc(100dvh - 80px))",
            overflowY: "auto",
            zIndex: 200,
            background: "var(--bg)",
            border: "1px solid var(--border)",
            borderRadius: "1.25rem",
            boxShadow: "0 16px 40px #0b162822",
            color: "var(--fg)",
          }}
        >
          <header
            style={{
              display: "flex",
              justifyContent: "space-between",
              alignItems: "center",
              padding: "0.875rem 1rem",
              borderBottom: "1px solid var(--border)",
            }}
          >
            <strong style={{ fontFamily: "Be Vietnam Pro" }}>Notifications</strong>
            <button type="button" className="min-h-9 px-1 text-xs font-semibold text-[var(--primary)] disabled:opacity-60" disabled={busy} onClick={() => void sync()}>
              Refresh
            </button>
            <button
              type="button"
              disabled={!unread || busy}
              onClick={() => {
                markRemindersRead(unreadReminders.map((item) => item.id))
                if (remoteUnread) void sync(notificationApi.markAllRead)
              }}
              style={{
                border: 0,
                background: "none",
                color: unread ? "var(--primary)" : "var(--muted)",
                cursor: unread ? "pointer" : "default",
                fontSize: "0.75rem",
                fontWeight: 600,
              }}
            >
              Mark all as read
            </button>
          </header>
          {error && (
            <div className="space-y-2 px-4 py-3 text-sm">
              <p role="alert">{error}</p>
            </div>
          )}
          {reminders.length > 0 && (
            <div role="group" aria-label="Reservation reminders">
              <p className="px-4 pt-3 text-xs font-semibold text-[var(--muted)]">Reservation reminders</p>
              {reminders.map((item) => {
                const isRead = readReminders.has(item.id)
                const { time, location } = reservationReminderDetails(item, siteNames[item.siteId])
                return (
                  <button
                    key={item.id}
                    type="button"
                    className="notification-row flex min-h-11 w-full gap-3 border-b border-[var(--border)] px-4 py-3 text-left"
                    aria-label={`${item.title}. ${time}. ${location}.${isRead ? " Read." : " Mark as read."}`}
                    disabled={isRead}
                    onClick={() => markRemindersRead([item.id])}
                  >
                    <span aria-hidden="true" className={`mt-1.5 size-2 shrink-0 rounded-full ${isRead ? "" : "bg-[var(--primary)]"}`} />
                    <span className="min-w-0">
                      <strong className="block text-sm">{item.title}</strong>
                      <span className="block break-words text-xs text-[var(--muted)]">
                        <time dateTime={new Date(item.until).toISOString()}>{time}</time>
                        {" · "}{location}
                      </span>
                    </span>
                  </button>
                )
              })}
            </div>
          )}
          {notifications.length === 0 && reminders.length === 0 ? (
            <p
              style={{
                padding: "1.5rem 1rem",
                margin: 0,
                textAlign: "center",
                color: "var(--muted)",
                fontSize: "0.85rem",
              }}
            >
              {busy ? <span role="status">Loading notifications…</span> : error ? null : "You are all caught up."}
            </p>
          ) : (
            notifications.map((item) => (
              <button
                type="button"
                className="notification-row"
                key={item.id}
                disabled={item.isRead || busy}
                aria-label={`${
                  item.isRead ? "Read" : "Mark as read"
                }: ${item.title}`}
                onClick={() => void sync(() => notificationApi.markRead(item.id))}
                style={{
                  display: "flex",
                  gap: "0.65rem",
                  width: "100%",
                  padding: "0.85rem 1rem",
                  border: 0,
                  borderBottom: "1px solid var(--border)",
                  background: item.isRead ? "var(--bg)" : "var(--primary)0a",
                  textAlign: "left",
                  cursor: item.isRead ? "default" : "pointer",
                  color: "var(--fg)",
                }}
              >
                <span
                  aria-hidden="true"
                  style={{
                    flexShrink: 0,
                    width: 8,
                    height: 8,
                    marginTop: 5,
                    borderRadius: "50%",
                    background: item.isRead ? "transparent" : "#ef4444",
                  }}
                />
                <span style={{ minWidth: 0 }}>
                  <strong style={{ display: "block", fontSize: "0.82rem" }}>
                    {item.title}
                  </strong>
                  <span
                    style={{
                      display: "block",
                      marginTop: 3,
                      fontSize: "0.78rem",
                      lineHeight: 1.45,
                      color: "var(--muted)",
                    }}
                  >
                    {item.message}
                  </span>
                  <time
                    dateTime={item.createdAt}
                    style={{
                      display: "block",
                      marginTop: 5,
                      fontSize: "0.68rem",
                      color: "var(--muted)",
                    }}
                  >
                    {new Date(item.createdAt).toLocaleString()}
                  </time>
                </span>
              </button>
            ))
          )}
        </section>
    </div>
  )
}
