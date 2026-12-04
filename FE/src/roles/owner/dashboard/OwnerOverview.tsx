import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import { useEffect, useMemo, useRef, useState } from 'react';
import { parkingApi, type Site, type Operator } from '../../../lib/parkingApi';
import { PageHeader } from '../../../components/ui/PageHeader';
import { useServerRefresh } from '../../../lib/serverRefresh';
import { OwnerRevenueOverview } from '../revenue/OwnerRevenueOverview';

export function OwnerOverview({ selectedSiteId, onSiteChange, sites, operators, rosterUnavailable, revenueReady, generation, onOpenFinancial }: {
  selectedSiteId: string;
  onSiteChange: (siteId: string) => void;
  sites: Site[];
  operators: Operator[];
  rosterUnavailable: boolean;
  revenueReady: boolean;
  generation: number;
  onOpenFinancial: () => void;
}) {
  const [liveCapacity, setLiveCapacity] = useState<{ available: number; total: number } | null>(null);
  const refreshCapacity = useRef<(() => Promise<void>) | null>(null);
  const visibleSiteIds = useMemo(() => (selectedSiteId === 'all' ? sites : sites.filter(site => site.id === selectedSiteId)).map(site => site.id), [selectedSiteId, sites]);
  const capacityScope = visibleSiteIds.join(',');

  useEffect(() => {
    let active = true;
    let pending = false;
    setLiveCapacity(null);
    if (!visibleSiteIds.length) { setLiveCapacity({ available: 0, total: 0 }); return; }
    const refresh = async () => {
      if (!active || pending) return;
      pending = true;
      const results = await Promise.allSettled(visibleSiteIds.map(id => parkingApi.structure(id)));
      pending = false;
      if (!active) return;
      const values = results.map(result => {
        if (result.status !== 'fulfilled') return null;
        const siteViews = result.value.capacityViews.filter(view => view.unitId === null);
        return siteViews.length && siteViews.every(view => view.available !== null)
          ? { available: siteViews.reduce((sum, view) => sum + (view.available ?? 0), 0), total: siteViews.reduce((sum, view) => sum + view.total, 0) }
          : null;
      });
      setLiveCapacity(values.every(value => value !== null) ? values.reduce((sum, value) => ({ available: sum.available + (value?.available ?? 0), total: sum.total + (value?.total ?? 0) }), { available: 0, total: 0 }) : null);
    };
    refreshCapacity.current = refresh;
    void refresh();
    return () => { active = false; };
  }, [visibleSiteIds]);
  useServerRefresh(capacityScope || undefined, () => refreshCapacity.current?.());

  // Build the view data from the owner's sites, then apply the global site selection before aggregating stats.
  const overview = useMemo(() => {
    const visibleSites = selectedSiteId === 'all' ? sites : sites.filter(site => site.id === selectedSiteId);
    const siteIds = new Set(visibleSites.map(site => site.id));
    const capacity = visibleSites.reduce((sum, site) => sum + site.totalPhysicalCapacity, 0);
    const visibleOperators = operators.filter(operator => selectedSiteId === 'all' || operator.siteIds.includes(selectedSiteId));
    return { capacity, employeeCount: visibleOperators.length, siteCount: siteIds.size, visibleSites };
  }, [selectedSiteId, sites, operators]);

  const stats = [
    { label: 'Available Slots', value: `${liveCapacity === null ? '—' : liveCapacity.available.toLocaleString('en-US')}/${(liveCapacity?.total ?? overview.capacity).toLocaleString('en-US')}` },
    { label: 'Total Employees', value: rosterUnavailable ? '—' : overview.employeeCount.toLocaleString('en-US') },
  ];
  const revenueSite = selectedSiteId === 'all' && sites.length === 1 ? sites[0] : sites.find(site => site.id === selectedSiteId);

  return (
    <section className="space-y-6">
      <div className="management-title-row">
        <PageHeader title="Owner Overview" description="Combined performance for the selected parking sites." />
        <label className="management-site-filter"><span>Site</span><RoundedSelect className="input" value={selectedSiteId} onChange={event => onSiteChange(event.target.value)}><option value="all">All Sites</option>{sites.map(site => <option key={site.id} value={site.id}>{site.name}</option>)}</RoundedSelect></label>
      </div>
      <div className="space-y-5">
        <div className="grid gap-4 sm:grid-cols-2">
          {stats.map(stat => <article key={stat.label} className="owner-kpi"><p className="text-sm text-[var(--muted)]">{stat.label}</p><p className="mt-2 text-2xl font-semibold tabular-nums text-[var(--fg)]">{stat.value}</p></article>)}
        </div>
        {revenueReady && <OwnerRevenueOverview site={revenueSite} generation={generation} onOpenFinancial={onOpenFinancial} />}
        <section className="management-side-panel" aria-labelledby="owner-sites-heading">
          <div className="management-panel-heading"><div><h2 id="owner-sites-heading">Parking sites</h2><p>Capacity across the current selection</p></div><span className="management-panel-count">{overview.siteCount}</span></div>
          <div className="management-site-list">
            {overview.visibleSites.length ? overview.visibleSites.slice(0, 5).map(site => (
              <div className="management-site-row" key={site.id}>
                <span className="management-site-symbol" aria-hidden="true">P</span>
                <span className="management-site-copy"><strong>{site.name}</strong><small>{site.address}</small></span>
                <span className="management-site-number">{site.totalPhysicalCapacity.toLocaleString('en-US')}<small>spaces</small></span>
              </div>
            )) : <p className="management-empty">No parking sites in this selection.</p>}
          </div>
        </section>
      </div>
      <p className="text-base sm:text-sm text-[var(--muted)]">Available slots come from the live site structure. The denominator is physical capacity.</p>
    </section>
  );
}
