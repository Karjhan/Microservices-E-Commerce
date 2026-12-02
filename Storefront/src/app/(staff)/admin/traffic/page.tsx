'use client';

import { PeriodSelector } from '@/components/admin/period-selector';
import { TrafficChart } from '@/components/admin/charts/traffic-chart';
import { TopProductsTable } from '@/components/admin/traffic/top-products-table';
import { TopSearchesTable } from '@/components/admin/traffic/top-searches-table';
import { TrafficKpis } from '@/components/admin/traffic/traffic-kpis';
import { useDashboardPeriod } from '@/hooks/queries/use-dashboard';
import { useProductInterest, useTraffic } from '@/hooks/queries/use-traffic';

export default function AdminTrafficPage() {
  const { preset, range, selectPreset, selectCustom } = useDashboardPeriod();
  const traffic = useTraffic(range);
  const interest = useProductInterest(range);

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-1">
        <h1 className="text-2xl font-bold">Traffic</h1>
        <p className="text-sm text-muted-foreground">
          How shoppers find and browse the store. Every figure follows the period you pick.
        </p>
      </div>

      <PeriodSelector preset={preset} range={range} onPreset={selectPreset} onCustom={selectCustom} />

      <TrafficKpis summary={traffic.summary} />

      <TrafficChart series={traffic.series} />

      <div className="grid gap-4 lg:grid-cols-2">
        <TopProductsTable interest={interest} />
        <TopSearchesTable searches={traffic.topSearches} />
      </div>

      <p className="text-xs text-muted-foreground" data-testid="traffic-notes">
        Unique visitors are counted per day, so someone who returns on another day is counted again. Traffic
        collection is best-effort: visits from search engines and other bots, and from administrators, are left out,
        and a small number of page views may be missing. No personal data is stored.
      </p>
    </div>
  );
}