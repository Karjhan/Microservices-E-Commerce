'use client';

import type { UseQueryResult } from '@tanstack/react-query';
import { Activity } from 'lucide-react';
import { CartesianGrid, Legend, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { EmptyState } from '@/components/shared/empty-state';
import { ErrorFallback } from '@/components/shared/error-fallback';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import type { PageViewsSeries, TrafficPoint } from '@/lib/api/traffic';
import { formatDay } from '@/lib/period';
import { cn } from '@/lib/utils';

const compact = new Intl.NumberFormat('en-US', { notation: 'compact', maximumFractionDigits: 1 });

interface TrafficChartProps {
  series: UseQueryResult<PageViewsSeries>;
}

export function TrafficChart({ series }: TrafficChartProps) {
  const points = series.data?.points ?? [];
  const hasTraffic = points.some((p) => p.visits > 0 || p.pageViews > 0);

  return (
    <Card data-testid="traffic-chart-card" className="min-w-0">
      <CardHeader>
        <CardTitle>Visits and page views</CardTitle>
      </CardHeader>
      <CardContent aria-busy={series.isFetching}>
        {series.isPending ? (
          <Skeleton className="h-64 w-full" />
        ) : series.isError && !series.data ? (
          <ErrorFallback
            title="Could not load traffic"
            message="The traffic chart is unavailable right now."
            onRetry={() => series.refetch()}
          />
        ) : !hasTraffic ? (
          <EmptyState
            icon={<Activity className="h-10 w-10" />}
            title="No visits in this period"
            description="Visits appear here once shoppers browse the store during the selected dates."
          />
        ) : (
          <div
            className={cn('h-64 w-full', series.isPlaceholderData && 'opacity-60 transition-opacity')}
            role="img"
            aria-label={`Daily visits and page views, ${points.length} days`}
            data-testid="traffic-chart"
            data-points={points.length}
            data-visits={points.reduce((sum, p) => sum + p.visits, 0)}
            data-page-views={points.reduce((sum, p) => sum + p.pageViews, 0)}
          >
            <ResponsiveContainer width="100%" height="100%">
              <LineChart data={points} margin={{ top: 8, right: 8, bottom: 0, left: 0 }}>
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
                <Tooltip content={<TrafficTooltip />} />
                <Legend verticalAlign="bottom" height={28} iconType="plainline" wrapperStyle={{ fontSize: 12 }} />
                <Line
                  type="monotone"
                  dataKey="pageViews"
                  name="Page views"
                  stroke="#6366f1"
                  strokeWidth={2}
                  dot={false}
                  isAnimationActive={false}
                />
                <Line
                  type="monotone"
                  dataKey="visits"
                  name="Visits"
                  stroke="#14b8a6"
                  strokeWidth={2}
                  dot={false}
                  isAnimationActive={false}
                />
              </LineChart>
            </ResponsiveContainer>
          </div>
        )}
      </CardContent>
    </Card>
  );
}

interface TooltipProps {
  active?: boolean;
  payload?: { payload: TrafficPoint }[];
}

function TrafficTooltip({ active, payload }: TooltipProps) {
  const point = payload?.[0]?.payload;
  if (!active || !point) return null;

  return (
    <div className="rounded-md border bg-popover px-3 py-2 text-xs shadow-md">
      <p className="font-medium">{formatDay(point.date)}</p>
      <p>
        {point.visits.toLocaleString('en-US')} {point.visits === 1 ? 'visit' : 'visits'}
      </p>
      <p className="text-muted-foreground">
        {point.pageViews.toLocaleString('en-US')} {point.pageViews === 1 ? 'page view' : 'page views'}
      </p>
    </div>
  );
}