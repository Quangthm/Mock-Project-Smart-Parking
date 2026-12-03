import { useState } from "react"

import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { Badge } from "../../../components/ui/Badge"
import { PageHeader } from "../../../components/ui/PageHeader"
import { AdminPolicyConsole } from "./AdminPolicyConsole"
import { EffectivePolicyView } from "./EffectivePolicyView"
import { IntegrationSettingsView } from "./IntegrationSettingsView"

type TabId = "policies" | "effective" | "integrations" | "devices" | "parameters"

const TABS: Array<{ id: TabId; label: string; icon: string }> = [
  { id: "policies", label: "Operational Policies", icon: "clipboard" },
  { id: "effective", label: "Effective Policy", icon: "target" },
  { id: "integrations", label: "Integrations", icon: "link" },
  { id: "devices", label: "Device Connectivity", icon: "link" },
  { id: "parameters", label: "Platform Parameters", icon: "sliders" },
]

const UNAVAILABLE_SETTINGS = {
  devices: {
    title: "Device Connectivity",
    description: "Live device status and controls are unavailable in Admin.",
    items: ["AI cameras", "Barrier gates", "Occupancy sensors"],
  },
  parameters: {
    title: "Platform Parameters",
    description: "Platform-wide controls are unavailable in Admin. Reservation rules are managed under Operational Policies.",
    items: ["Platform fee", "System-wide maintenance"],
  },
}

export function SystemConfig() {
  const [tab, setTab] = useState<TabId>("policies")
  const unavailable = tab === "devices" || tab === "parameters" ? UNAVAILABLE_SETTINGS[tab] : null

  function onTabKeyDown(event: React.KeyboardEvent<HTMLButtonElement>, index: number) {
    if (event.key !== "ArrowRight" && event.key !== "ArrowLeft") return
    event.preventDefault()
    const next = (index + (event.key === "ArrowRight" ? 1 : -1) + TABS.length) % TABS.length
    setTab(TABS[next].id)
    document.getElementById(`system-tab-${TABS[next].id}`)?.focus()
  }

  return (
    <div className="system-config-page">
      <PageHeader
        title="System Configuration"
        variant="compact"
        description="Manage operational policies and view integration availability."
      />

      <div
        role="tablist"
        aria-label="System configuration sections"
        className="mt-4 flex flex-wrap gap-1.5"
        style={{ border: "1px solid var(--border)", borderRadius: 999, background: "var(--card)", padding: 5, width: "fit-content", maxWidth: "100%" }}
      >
        {TABS.map((item, index) => {
          const active = tab === item.id
          return (
            <button
              key={item.id}
              type="button"
              role="tab"
              id={`system-tab-${item.id}`}
              aria-selected={active}
              aria-controls={`system-panel-${item.id}`}
              tabIndex={active ? 0 : -1}
              onClick={() => setTab(item.id)}
              onKeyDown={(event) => onTabKeyDown(event, index)}
              className="inline-flex items-center gap-2 rounded-full px-3.5 py-2 text-sm font-semibold transition-colors focus-visible:outline-2 focus-visible:outline-offset-2"
              style={{
                border: "none",
                cursor: "pointer",
                background: active ? "var(--primary)" : "transparent",
                color: active ? "var(--primary-fg)" : "var(--muted)",
              }}
            >
              <UntitledIcon name={item.icon} size={16} />
              {item.label}
            </button>
          )
        })}
      </div>

      <div
        key={tab}
        id={`system-panel-${tab}`}
        role="tabpanel"
        aria-labelledby={`system-tab-${tab}`}
        className="animate-in"
        style={{ marginTop: "1.25rem" }}
      >
        {tab === "policies" && <AdminPolicyConsole />}

        {tab === "effective" && <EffectivePolicyView />}

        {tab === "integrations" && <IntegrationSettingsView />}

        {unavailable && (
          <section className="card system-config-card max-w-2xl" aria-labelledby="unavailable-settings-heading">
            <h3 id="unavailable-settings-heading" className="font-semibold">{unavailable.title}</h3>
            <p className="mt-2 text-sm text-[var(--muted)]">{unavailable.description}</p>
            <ul className="mt-4 divide-y divide-[var(--border)]">
              {unavailable.items.map(item => (
                <li key={item} className="flex flex-wrap items-center justify-between gap-2 py-3 text-sm">
                  <span>{item}</span>
                  <Badge tone="muted">Unavailable</Badge>
                </li>
              ))}
            </ul>
          </section>
        )}
      </div>
    </div>
  )
}
