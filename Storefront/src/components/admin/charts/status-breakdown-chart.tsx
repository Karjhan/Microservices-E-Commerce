'use client';

import type { UseQueryResult } from '@tanstack/react-query';
import { ShoppingBag } from 'lucide-react';
import { Bar, BarChart, CartesianGrid, Cell, LabelList, ResponsiveContainer, XAxis, YAxis } from 'recharts';
import { EmptyState } from '@/components/shared/empty-state';
import { ErrorFallback } from '@/components/shared/error-fallback';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import type { SalesSummary } from '@/lib/api/reports';
import { ORDER_STATUS_COLORS, ORDER_STATUS_LABELS } from '@/lib/dashboard';
import { cn } from '@/lib/utils';

const ROW_HEIGHT = 36;

interface StatusBreakdownChartProps {
  summary: UseQueryResult<SalesSummary>;
}

export function StatusBreakdownChart({ summary }: StatusBreakdownChartProps) {
  const rows = (summary.data?.ordersByStatus ?? []).map((s) => ({
    status: s.status,
    label: ORDER_STATUS_LABELS[s.status] ?? s.status,
    count: s.count,
  }));
  const total = rows.reduce((sum, r) => sum + r.count, 0);

  return (
    <Card data-testid="status-chart-card" className="min-w-0">
      <CardHeader>
        <CardTitle>Orders by status</CardTitle>
      </CardHeader>
      <CardContent aria-busy={summary.isFetching}>
        {summary.isPending ? (
          <Skeleton className="h-64 w-full" />
        ) : summary.isError && !summary.data ? (
          <ErrorFallback
            title="Could not load orders"
            message="The status breakdown is unavailable right now."
            onRetry={() => summary.refetch()}
          />
        ) : total === 0 ? (
          <EmptyState
            icon={<ShoppingBag className="h-10 w-10" />}
            title="No orders in this period"
            description="Orders placed in the selected dates are grouped by status here."
          />
        ) : (
          <div
            className={cn('w-full', summary.isPlaceholderData && 'opacity-60 transition-opacity')}
            style={{ height: rows.length * ROW_HEIGHT + 24 }}
            role="img"
            aria-label={`Orders by status: ${rows.map((r) => `${r.label} ${r.count}`).join(', ')}`}
            data-testid="status-chart"
            data-total={total}
          >
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={rows} layout="vertical" margin={{ top: 0, right: 32, bottom: 0, left: 0 }}>
                <CartesianGrid horizontal={false} strokeDasharray="3 3" />
                <XAxis type="number" hide allowDecimals={false} />
                <YAxis
                  type="category"
                  dataKey="label"
                  width={104}
                  tick={{ fontSize: 12 }}
                  tickLine={false}
                  axisLine={false}
                  interval={0}
                />
                <Bar dataKey="count" radius={4} isAnimationActive={false} minPointSize={2}>
                  {rows.map((r) => (
                    <Cell key={r.status} fill={ORDER_STATUS_COLORS[r.status] ?? '#9ca3af'} />
                  ))}
                  <LabelList dataKey="count" position="right" style={{ fontSize: 12 }} />
                </Bar>
              </BarChart>
            </ResponsiveContainer>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
