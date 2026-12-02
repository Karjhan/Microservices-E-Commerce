'use client';

import type { UseQueryResult } from '@tanstack/react-query';
import { KpiCard, type CardSpec } from '@/components/admin/dashboard/kpi-cards';
import { cn } from '@/lib/utils';
import type { TrafficSummary } from '@/lib/api/traffic';

interface TrafficKpisProps {
  summary: UseQueryResult<TrafficSummary>;
}

const format = (value: number) => value.toLocaleString('en-US');

export function TrafficKpis({ summary }: TrafficKpisProps) {
  const data = summary.data;
  const loading = summary.isPending;
  const failed = summary.isError && !data;

  const cards: CardSpec[] = [
    {
      id: 'visits',
      title: 'Visits',
      value: data?.visits ?? null,
      previous: data?.previous?.visits ?? null,
      format,
      upIsGood: true,
      loading,
      failed,
    },
    {
      id: 'unique-visitors',
      title: 'Unique visitors',
      value: data?.uniqueVisitors ?? null,
      previous: data?.previous?.uniqueVisitors ?? null,
      format,
      upIsGood: true,
      loading,
      failed,
    },
    {
      id: 'page-views',
      title: 'Page views',
      value: data?.pageViews ?? null,
      previous: data?.previous?.pageViews ?? null,
      format,
      upIsGood: true,
      loading,
      failed,
    },
  ];

  return (
    <div
      className={cn(
        'grid grid-cols-1 gap-4 sm:grid-cols-3',
        summary.isPlaceholderData && 'opacity-60 transition-opacity'
      )}
      aria-busy={summary.isFetching}
    >
      {cards.map((card) => (
        <KpiCard key={card.id} {...card} />
      ))}
    </div>
  );
}