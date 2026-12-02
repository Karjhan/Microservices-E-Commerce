'use client';

import type { UseQueryResult } from '@tanstack/react-query';
import { TrendingUp } from 'lucide-react';
import { Area, AreaChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { EmptyState } from '@/components/shared/empty-state';
import { ErrorFallback } from '@/components/shared/error-fallback';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import type { RevenuePoint, RevenueSeries } from '@/lib/api/reports';
import { formatDay } from '@/lib/period';
import { cn, formatCurrency } from '@/lib/utils';

const compact = new Intl.NumberFormat('en-US', { notation: 'compact', maximumFractionDigits: 1 });

interface RevenueChartProps {
  series: UseQueryResult<RevenueSeries>;
  currency: string;
}

export function RevenueChart({ series, currency }: RevenueChartProps) {
  const points = series.data?.points ?? [];
  const hasSales = points.some((p) => p.orderCount > 0 || p.revenue > 0);

  return (
    <Card data-testid="revenue-chart-card" className="min-w-0">
      <CardHeader>
        <CardTitle>Revenue over time</CardTitle>
      </CardHeader>
      <CardContent aria-busy={series.isFetching}>
        {series.isPending ? (
          <Skeleton className="h-64 w-full" />
        ) : series.isError && !series.data ? (
          <ErrorFallback
            title="Could not load revenue"
            message="The revenue chart is unavailable right now."
            onRetry={() => series.refetch()}
          />
        ) : !hasSales ? (
          <EmptyState
            icon={<TrendingUp className="h-10 w-10" />}
            title="No sales in this period"
            description="Revenue appears here once orders come in for the selected dates."
          />
        ) : (
          <div
            className={cn('h-64 w-full', series.isPlaceholderData && 'opacity-60 transition-opacity')}
            role="img"
            aria-label={`Daily revenue, ${points.length} days`}
            data-testid="revenue-chart"
            data-points={points.length}
            data-total={points.reduce((sum, p) => sum + p.revenue, 0)}
          >
            <ResponsiveContainer width="100%" height="100%">
              <AreaChart data={points} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
                <defs>
                  <linearGradient id="revenueFill" x1="0" y1="0" x2="0" y2="1">
                    <stop offset="5%" stopColor="#6366f1" stopOpacity={0.35} />
                    <stop offset="95%" stopColor="#6366f1" stopOpacity={0} />
                  </linearGradient>
                </defs>
                <CartesianGrid strokeDasharray="3 3" vertical={false} />
                <XAxis
                  dataKey="date"
                  tickFormatter={(day: string) => formatDay(day, { year: undefined })}
                  tick={{ fontSize: 11 }}
                  minTickGap={24}
                  tickMargin={6}
                />
                <YAxis
                  tickFormatter={(value: number) => compact.format(value)}
                  tick={{ fontSize: 11 }}
                  width={44}
                  allowDecimals={false}
                />
                <Tooltip content={<RevenueTooltip currency={currency} />} />
                <Area
                  type="monotone"
                  dataKey="revenue"
                  stroke="#6366f1"
                  strokeWidth={2}
                  fill="url(#revenueFill)"
                  isAnimationActive={false}
                />
              </AreaChart>
            </ResponsiveContainer>
          </div>
        )}
      </CardContent>
    </Card>
  );
}

interface TooltipProps {
  active?: boolean;
  payload?: { payload: RevenuePoint }[];
  currency: string;
}

function RevenueTooltip({ active, payload, currency }: TooltipProps) {
  const point = payload?.[0]?.payload;
  if (!active || !point) return null;

  return (
    <div className="rounded-md border bg-popover px-3 py-2 text-xs shadow-md">
      <p className="font-medium">{formatDay(point.date)}</p>
      <p>{formatCurrency(point.revenue, currency)}</p>
      <p className="text-muted-foreground">
        {point.orderCount} {point.orderCount === 1 ? 'order' : 'orders'}
      </p>
    </div>
  );
}
