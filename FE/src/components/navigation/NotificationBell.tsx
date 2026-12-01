import { useEffect, useRef, useState } from "react"
import { getSessionGeneration } from "../../lib/authApi"
import { notificationsApi, type BackendNotificationDto } from "../../lib/notificationsApi"

interface NotificationItem {
  id: string
  templateCode: string
  originatingEvent: string
  title: string
  message: string
  timestamp: string
  isRead: boolean
}

function mapNotification(dto: BackendNotificationDto): NotificationItem {
  return {
    id: dto.id,
    templateCode: dto.templateCode,
    originatingEvent: dto.originatingEvent,
    title: dto.title || dto.templateCode,
    message: dto.message || "Cập nhật mới từ hệ thống SmartParking.",
    timestamp: dto.createdAt,
    isRead: dto.isRead,
  }
}

export function NotificationBell({ userId }: { userId: string }) {
  const [open, setOpen] = useState(false)
  const [notifications, setNotifications] = useState<NotificationItem[]>([])
  const [loadError, setLoadError] = useState("")

  const rootRef = useRef<HTMLDivElement>(null)
  const triggerRef = useRef<HTMLButtonElement>(null)

  const unread = notifications.filter((item) => !item.isRead).length

  useEffect(() => {
    if (!userId) {
      setNotifications([])
      return
    }
    let active = true
    const generation = getSessionGeneration()

    const load = async () => {
      try {
        const items = await notificationsApi.list(50)
        if (!active || generation !== getSessionGeneration()) return
        setNotifications(items.map(mapNotification))
        setLoadError("")
      } catch (err) {
        if (!active || generation !== getSessionGeneration()) return
        setNotifications([])
        setLoadError(err instanceof Error ? err.message : "Could not load notifications.")
      }
    }

    void load()

    const onRefresh = () => {
      void load()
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

    window.addEventListener("sp:notifications-refresh", onRefresh)
    document.addEventListener("mousedown", closeOnOutside)
    document.addEventListener("keydown", closeOnEscape)

    return () => {
      active = false
      window.removeEventListener("sp:notifications-refresh", onRefresh)
      document.removeEventListener("mousedown", closeOnOutside)
      document.removeEventListener("keydown", closeOnEscape)
    }
  }, [userId])

  async function handleMarkRead(item: NotificationItem) {
    if (!item.isRead) {
      setNotifications((prev) => prev.map((n) => (n.id === item.id ? { ...n, isRead: true } : n)))
      try {
        await notificationsApi.markRead(item.id)
      } catch {
        // Reload authoritative state on next refresh
      }
    }

    const code = `${item.templateCode} ${item.originatingEvent}`.toUpperCase()
    if (code.includes("APPEAL") || code.includes("REFUND") || code.includes("SUPPORT")) {
      window.dispatchEvent(new CustomEvent("sp:dashboard-nav", { detail: "support" }))
      setOpen(false)
    } else if (code.includes("TICKET")) {
      window.dispatchEvent(new CustomEvent("sp:dashboard-nav", { detail: "tickets" }))
      setOpen(false)
    } else if (code.includes("PAYMENT") || code.includes("RESERVATION")) {
      window.dispatchEvent(new CustomEvent("sp:dashboard-nav", { detail: "history" }))
      setOpen(false)
    }
  }

  async function handleMarkAllRead() {
    if (!unread) return
    setNotifications((prev) => prev.map((n) => ({ ...n, isRead: true })))
    try {
      await notificationsApi.markAllRead()
    } catch {
      // Ignore transient UI error
    }
  }

  return (
    <div ref={rootRef} style={{ position: "relative" }}>
      <button
        ref={triggerRef}
        type="button"
        className="notification-trigger"
        onClick={() => setOpen((value) => !value)}
        aria-label={`Notifications${unread ? `, ${unread} unread` : ""}`}
        aria-expanded={open}
        aria-controls="smartparking-notification-panel"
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
        <svg width="20" height="20" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg" aria-hidden="true">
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
              minWidth: 20,
              height: 20,
              padding: "0 5px",
              borderRadius: 99,
              background: "#343434",
              color: "#fff",
              fontSize: 14,
              lineHeight: "20px",
              fontWeight: 700,
            }}
          >
            {unread > 99 ? "99+" : unread}
          </span>
        )}
      </button>
      <section
        id="smartparking-notification-panel"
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
          <strong style={{ fontFamily: "Be Vietnam Pro", fontSize: "0.95rem" }}>Notifications</strong>
          <button
            type="button"
            disabled={!unread}
            onClick={() => void handleMarkAllRead()}
            style={{
              border: 0,
              background: "none",
              color: unread ? "var(--primary)" : "var(--muted)",
              cursor: unread ? "pointer" : "default",
              fontSize: "0.875rem",
              fontWeight: 600,
            }}
          >
            Mark all as read
          </button>
        </header>
        {loadError && (
          <p className="px-4 py-3 text-sm text-[var(--muted)]" role="status">
            {loadError}
          </p>
        )}
        {!loadError && notifications.length === 0 ? (
          <p
            style={{
              padding: "1.5rem 1rem",
              margin: 0,
              textAlign: "center",
              color: "var(--muted)",
              fontSize: "0.875rem",
            }}
          >
            You are all caught up.
          </p>
        ) : (
          notifications.map((item) => (
            <button
              type="button"
              className="notification-row"
              key={item.id}
              title={item.isRead ? "Read notification" : "Mark as read"}
              aria-label={`${item.isRead ? "Read" : "Mark as read"}: ${item.title}`}
              onClick={() => void handleMarkRead(item)}
              style={{
                display: "flex",
                gap: "0.65rem",
                width: "100%",
                padding: "0.85rem 1rem",
                border: 0,
                borderBottom: "1px solid var(--border)",
                background: item.isRead ? "var(--bg)" : "var(--primary)0a",
                textAlign: "left",
                cursor: "pointer",
                color: "var(--fg)",
              }}
            >
              <span
                aria-hidden="true"
                style={{
                  flexShrink: 0,
                  width: 8,
                  height: 8,
                  marginTop: 6,
                  borderRadius: "50%",
                  background: item.isRead ? "transparent" : "var(--primary)",
                }}
              />
              <span style={{ minWidth: 0 }}>
                <strong style={{ display: "block", fontSize: "0.875rem" }}>{item.title}</strong>
                <span
                  style={{
                    display: "block",
                    marginTop: 3,
                    fontSize: "0.875rem",
                    lineHeight: 1.45,
                    color: "var(--muted)",
                  }}
                >
                  {item.message}
                </span>
                <time
                  style={{
                    display: "block",
                    marginTop: 5,
                    fontSize: "0.875rem",
                    color: "var(--muted)",
                  }}
                >
                  {new Date(item.timestamp).toLocaleString()}
                </time>
              </span>
            </button>
          ))
        )}
      </section>
    </div>
  )
}
