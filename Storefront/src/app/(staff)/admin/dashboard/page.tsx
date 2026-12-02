'use client';

import { useState } from 'react';
import { PeriodSelector } from '@/components/admin/period-selector';
import { RevenueChart } from '@/components/admin/charts/revenue-chart';
import { StatusBreakdownChart } from '@/components/admin/charts/status-breakdown-chart';
import { AttentionList } from '@/components/admin/dashboard/attention-list';
import { BestSellersTable } from '@/components/admin/dashboard/best-sellers-table';
import { KpiCards } from '@/components/admin/dashboard/kpi-cards';
import { useDashboard, useDashboardPeriod } from '@/hooks/queries/use-dashboard';
import type { BestSellerSort } from '@/lib/api/reports';

export default function AdminDashboardPage() {
  const { preset, range, selectPreset, selectCustom } = useDashboardPeriod();
  const [bestSellerSort, setBestSellerSort] = useState<BestSellerSort>('units');
  const dashboard = useDashboard(range, bestSellerSort);

  const currency = dashboard.summary.data?.currency ?? 'EUR';

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-1">
        <h1 className="text-2xl font-bold">Dashboard</h1>
        <p className="text-sm text-muted-foreground">
          How the store is doing. Every figure follows the period you pick.
        </p>
      </div>

      <PeriodSelector preset={preset} range={range} onPreset={selectPreset} onCustom={selectCustom} />

      <KpiCards summary={dashboard.summary} payments={dashboard.paymentsSummary} />

      <div className="grid gap-4 lg:grid-cols-2">
        <RevenueChart series={dashboard.revenueSeries} currency={currency} />
        <StatusBreakdownChart summary={dashboard.summary} />
      </div>

      <div className="grid gap-4 lg:grid-cols-2">
        <BestSellersTable
          bestSellers={dashboard.bestSellers}
          sortBy={bestSellerSort}
          onSortChange={setBestSellerSort}
          currency={currency}
        />
        <AttentionList
          stockCounts={dashboard.stockCounts}
          paymentsSummary={dashboard.paymentsSummary}
          paymentsAttention={dashboard.paymentsAttention}
          ordersAttention={dashboard.ordersAttention}
          newCustomers={dashboard.newCustomers}
        />
      </div>
    </div>
  );
}
