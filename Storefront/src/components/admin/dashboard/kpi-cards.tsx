'use client';

import type { UseQueryResult } from '@tanstack/react-query';
import { ArrowDownRight, ArrowUpRight, Minus } from 'lucide-react';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { formatPercent, percentChange } from '@/lib/dashboard';
import { cn, formatCurrency } from '@/lib/utils';
import type { PaymentsSummary, SalesSummary } from '@/lib/api/reports';

interface KpiCardsProps {
  summary: UseQueryResult<SalesSummary>;
  payments: UseQueryResult<PaymentsSummary>;
}

export interface CardSpec {
  id: string;
  title: string;
  value: number | null;
  previous: number | null;
  format: (value: number) => string;
  upIsGood: boolean;
  loading: boolean;
  failed: boolean;
}

export function KpiCards({ summary, payments }: KpiCardsProps) {
  const sales = summary.data;
  const refunds = payments.data;
  const currency = sales?.currency ?? 'EUR';
  const money = (value: number) => formatCurrency(value, currency);

  const cards: CardSpec[] = [
    {
      id: 'revenue',
      title: 'Revenue',
      value: sales?.grossRevenue ?? null,
      previous: sales?.previous?.grossRevenue ?? null,
      format: money,
      upIsGood: true,
      loading: summary.isPending,
      failed: summary.isError && !sales,
    },
    {
      id: 'orders',
      title: 'Orders',
      value: sales?.orderCount ?? null,
      previous: sales?.previous?.orderCount ?? null,
      format: (v) => v.toLocaleString('en-US'),
      upIsGood: true,
      loading: summary.isPending,
      failed: summary.isError && !sales,
    },
    {
      id: 'average-order-value',
      title: 'Average order value',
      value: sales?.averageOrderValue ?? null,
      previous: sales?.previous?.averageOrderValue ?? null,
      format: money,
      upIsGood: true,
      loading: summary.isPending,
      failed: summary.isError && !sales,
    },
    {
      id: 'refunds',
      title: 'Refunds',
      value: refunds?.refundedAmount ?? null,
      previous: refunds?.previous?.refundedAmount ?? null,
      format: money,
      upIsGood: false,
      loading: payments.isPending,
      failed: payments.isError && !refunds,
    },
  ];

  return (
    <div
      className={cn(
        'grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4',
        (summary.isPlaceholderData || payments.isPlaceholderData) && 'opacity-60 transition-opacity'
      )}
      aria-busy={summary.isFetching || payments.isFetching}
    >
      {cards.map((card) => (
        <KpiCard key={card.id} {...card} />
      ))}
    </div>
  );
}

export function KpiCard({ id, title, value, previous, format, upIsGood, loading, failed }: CardSpec) {
  return (
    <Card data-testid={`kpi-${id}`} data-value={value ?? undefined} className="min-w-0">
      <CardHeader>
        <CardTitle className="text-sm font-medium text-muted-foreground">{title}</CardTitle>
      </CardHeader>
      <CardContent className="space-y-1">
        {loading ? (
          <>
            <Skeleton className="h-8 w-32" />
            <Skeleton className="h-4 w-24" />
          </>
        ) : failed || value === null ? (
          <p className="text-sm text-muted-foreground">Unavailable</p>
        ) : (
          <>
            <p className="break-words text-2xl font-bold" data-testid={`kpi-${id}-value`}>
              {format(value)}
            </p>
            <Change current={value} previous={previous} format={format} upIsGood={upIsGood} />
          </>
        )}
      </CardContent>
    </Card>
  );
}

function Change({
  current,
  previous,
  format,
  upIsGood,
}: {
  current: number;
  previous: number | null;
  format: (value: number) => string;
  upIsGood: boolean;
}) {
  if (previous === null) {
    return <p className="text-xs text-muted-foreground">No previous period to compare</p>;
  }

  const change = percentChange(current, previous);

  if (change === null) {
    return (
      <p className="flex items-center gap-1 text-xs text-muted-foreground" data-testid="kpi-change">
        <Minus className="h-3 w-3" aria-hidden />
        {current === 0 ? 'No change from the previous period' : 'None in the previous period'}
      </p>
    );
  }

  const direction = change > 0 ? 'up' : change < 0 ? 'down' : 'flat';
  const good = direction === 'flat' ? null : (direction === 'up') === upIsGood;
  const Icon = direction === 'up' ? ArrowUpRight : direction === 'down' ? ArrowDownRight : Minus;

  return (
    <p
      className="flex flex-wrap items-center gap-x-1 text-xs text-muted-foreground"
      data-testid="kpi-change"
      data-direction={direction}
    >
      <span
        className={cn(
          'inline-flex items-center gap-0.5 font-medium',
          good === true && 'text-green-600 dark:text-green-400',
          good === false && 'text-red-600 dark:text-red-400'
        )}
      >
        <Icon className="h-3 w-3" aria-hidden />
        {formatPercent(change)}
      </span>
      <span>vs {format(previous)} before</span>
    </p>
  );
}
