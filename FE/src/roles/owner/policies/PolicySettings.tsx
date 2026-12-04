import { useEffect, useState } from "react"
import { LotPolicyModal } from "../../../components/modals/LotPolicyModal"
import { PageHeader } from "../../../components/ui/PageHeader"
import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import { useApp } from "../../../context/AppContext"
import { parkingApi, type Site } from "../../../lib/parkingApi"
import { OperationalPolicyEditor } from "./OperationalPolicyEditor"
import { ParkingRates } from "./ParkingRates"
import { PolicyDraftEditor, starterPolicyDraft, type PolicyDraft } from "./PolicyDraftEditor"

type PlatformSection = "terms" | "privacy" | "payment-refund"
type SiteResult = { status: "loading" | "error" } | { status: "ready"; sites: Site[] }
const panelClass = "min-w-0 rounded-xl border border-[var(--border)] bg-[var(--card)] p-4 sm:p-5"
const emptyDraft: PolicyDraft = {}

export function PolicySettings() {
  const { user } = useApp()
  return user?.id ? <OwnerPolicyWorkspace key={user.id} /> : null
}

function OwnerPolicyWorkspace() {
  const [result, setResult] = useState<SiteResult>({ status: "loading" })
  const [retry, setRetry] = useState(0)
  const [selectedSiteId, setSelectedSiteId] = useState("")
  const [platform, setPlatform] = useState<PlatformSection>()
  const [textDrafts, setTextDrafts] = useState<Record<string, PolicyDraft>>({})
  const [textEditor, setTextEditor] = useState<Site | null>(null)

  useEffect(() => {
    let current = true
    parkingApi.list().then(
      sites => { if (current) setResult({ status: "ready", sites }) },
      () => { if (current) setResult({ status: "error" }) },
    )
    return () => { current = false }
  }, [retry])

  const sites = result.status === "ready" ? result.sites : []
  const site = sites.find(item => item.id === selectedSiteId) ?? sites[0]
  return <section aria-labelledby="policy-settings-title" className="grid min-w-0 gap-5 text-[var(--fg)]">
    <PageHeader id="policy-settings-title" title="Policy Settings" />

    <section className={panelClass} aria-labelledby="lot-policy-heading">
      <h2 id="lot-policy-heading" className="mb-4 text-lg font-semibold">Operational policies</h2>
      {result.status === "loading" && <p role="status" className="mt-4 text-sm">Loading parking lots…</p>}
      {result.status === "error" && <div role="alert" className="mt-4 flex flex-wrap items-center gap-3">
        <p>Could not load your parking lots.</p>
        <button type="button" className="btn-outline" onClick={() => { setResult({ status: "loading" }); setRetry(value => value + 1) }}>Try again</button>
      </div>}
      {result.status === "ready" && !site && <p className="mt-4 text-sm text-[var(--muted)]">You have no parking lots yet.</p>}
      {site && <OperationalPolicyEditor key={site.id} siteId={site.id} siteName={site.name} lotSelector={
        <div className="grid min-w-0 content-start gap-1">
          <span className="text-xs text-[var(--muted)]">Parking lot</span>
          <RoundedSelect aria-label="Parking lot" className="min-w-0" value={site.id} onChange={event => setSelectedSiteId(event.target.value)}>
            {sites.map(item => <option key={item.id} value={item.id}>{item.name}</option>)}
          </RoundedSelect>
          <p className="break-words text-xs text-[var(--muted)]">{site.address}</p>
        </div>
      } />}
    </section>

    {site && <ParkingRates key={site.id} siteId={site.id} siteName={site.name} />}

    {site && <section className={panelClass} aria-labelledby="text-policy-heading">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 id="text-policy-heading" className="text-lg font-semibold">Parking rules and pricing draft</h2>
          <p className="mt-1 text-sm text-[var(--muted)]">Preview written rules, rates, and deposit terms for {site.name}. This draft stays on this page.</p>
        </div>
        <button type="button" className="btn-outline" onClick={() => setTextEditor(site)}>Edit preview draft</button>
      </div>
    </section>}

    <section id="platform-policy" className={panelClass} aria-labelledby="platform-policy-heading">
      <h2 id="platform-policy-heading" className="text-lg font-semibold">Platform policies</h2>
      <p className="mt-1 text-sm text-[var(--muted)]">Review SmartParking’s terms, privacy policy, and payment rules.</p>
      <div className="mt-4 flex flex-wrap gap-2">
        {([{ label: "Terms of Service", view: "terms" }, { label: "Privacy Policy", view: "privacy" }, { label: "Payment & Refund", view: "payment-refund" }] as const)
          .map(item => <button key={item.view} type="button" className="btn-outline" onClick={() => setPlatform(item.view)}>{item.label}</button>)}
      </div>
    </section>
    {platform && <LotPolicyModal initialSource="platform" initialPlatformSection={platform} onClose={() => setPlatform(undefined)} />}
    {textEditor && <PolicyDraftEditor site={textEditor} defaults={starterPolicyDraft}
      overrides={textDrafts[textEditor.id] ?? emptyDraft} onClose={() => setTextEditor(null)} onKeep={draft => {
        setTextDrafts(current => ({ ...current, [textEditor.id]: draft }))
        setTextEditor(null)
      }} />}
  </section>
}
