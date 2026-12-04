import { useEffect, useState } from "react"

import { useApp } from "../../../context/AppContext"

import { Overview } from "./Overview"

import { Applications } from "../applications/Applications"

import { AuditLogView } from "../audit-log/AuditLogView"

import { SystemConfig } from "../system/SystemConfig"

import { AdminSettings } from "../setting/AdminSettings"
import { AssistantSettings } from "../setting/AssistantSettings"

import { Users } from "../users/Users"

import { DashboardSidebar } from "../../../components/layout/DashboardSidebar"
import { useLocation } from "react-router-dom"

type Tab = "overview" | "applications" | "drivers" | "audit" | "system" | "settings" | "assistant"

export function AdminDashboard() {
  const { user } = useApp()
  const location = useLocation()

  const [tab, setTab] = useState<Tab>(location.state?.adminTab === "applications" ? "applications" : "overview")

  useEffect(() => {
    const onNavigate = (event: Event) =>
      setTab((event as CustomEvent<Tab>).detail)

    window.addEventListener("sp:dashboard-nav", onNavigate)

    return () => window.removeEventListener("sp:dashboard-nav", onNavigate)
  }, [])

  if (user?.role !== "admin")
    return (
      <div role="alert" style={{ padding: "2rem", color: "var(--fg)" }}>
        Administrator access required.
      </div>
    )

  const NAV = [
    { id: "overview" as Tab, label: "Overview", icon: "📊" },

    { id: "applications" as Tab, label: "Applications", icon: "📝" },

    { id: "drivers" as Tab, label: "User Management", icon: "🚘" },

    { id: "audit" as Tab, label: "Audit Log", icon: "🔍" },

    { id: "system" as Tab, label: "System Config", icon: "sliders" },
    { id: "assistant" as Tab, label: "AI Chatbot", icon: "sparkles" },

    { id: "settings" as Tab, label: "Settings", icon: "🔧" },
  ]

  return (
    <DashboardSidebar
      groups={[
        {
          items: [
            {
              id: "overview",
              label: "Dashboard",
              icon: "⌂",
              active: tab === "overview",
              onClick: () => setTab("overview"),
            },
          ],
        },

        {
          label: "Accounts",
          items: [
            {
              id: "applications",
              label: "Applications",
              icon: "▤",
              active: tab === "applications",
              onClick: () => setTab("applications"),
            },

            {
              id: "drivers",
              label: "User management",
              icon: "♙",
              active: tab === "drivers",
              onClick: () => setTab("drivers"),
            },
          ],
        },

        {
          label: "System",
          items: [
            {
              id: "audit",
              label: "Audit log",
              icon: "◷",
              active: tab === "audit",
              onClick: () => setTab("audit"),
            },

            {
              id: "system",
              label: "System configuration",
              icon: "sliders",
              active: tab === "system",
              onClick: () => setTab("system"),
            },
            {
              id: "assistant",
              label: "AI Chatbot",
              icon: "sparkles",
              active: tab === "assistant",
              onClick: () => setTab("assistant"),
            },
          ],
        },
      ]}
    >
      <div className="admin-workspace-main" style={{ padding: "1.75rem", overflowY: "auto" }}>
        <div key={tab} className="animate-in">
          {tab === "overview" && <Overview onOpenAudit={() => setTab("audit")} />}
          {tab === "applications" && <Applications />}
          {tab === "drivers" && <Users />}
          {tab === "audit" && <AuditLogView />}
          {tab === "system" && <SystemConfig />}
          {tab === "assistant" && <AssistantSettings />}
          {tab === "settings" && <AdminSettings />}
        </div>
      </div>
    </DashboardSidebar>
  )
}
