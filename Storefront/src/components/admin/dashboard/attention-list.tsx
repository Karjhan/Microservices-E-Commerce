'use client';

import type { UseQueryResult } from '@tanstack/react-query';
import { ChevronRight } from 'lucide-react';
import Link from 'next/link';
import { Badge } from '@/components/ui/badge';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import type {
  AttentionOrders,
  AttentionPayments,
  NewCustomers,
  PaymentsSummary,
  StockCounts,
} from '@/lib/api/reports';
import { routes } from '@/lib/constants';
import { ORDER_STATUS_LABELS } from '@/lib/dashboard';
import { cn, formatCurrency, formatDate } from '@/lib/utils';

interface AttentionListProps {
  stockCounts: UseQueryResult<StockCounts>;
  paymentsSummary: UseQueryResult<PaymentsSummary>;
  paymentsAttention: UseQueryResult<AttentionPayments>;
  ordersAttention: UseQueryResult<AttentionOrders>;
  newCustomers: UseQueryResult<NewCustomers>;
}

interface RowSpec {
  id: string;
  label: string;
  hint?: string;
  count: number | undefined;
  loading: boolean;
  failed: boolean;
  href?: string;
  severity: 'critical' | 'warning' | 'info';
}

export function AttentionList({
  stockCounts,
  paymentsSummary,
  paymentsAttention,
  ordersAttention,
  newCustomers,
}: AttentionListProps) {
  const rows: RowSpec[] = [
    {
      id: 'out-of-stock',
      label: 'Out of stock',
      hint: 'Products with nothing left to sell',
      count: stockCounts.data?.out,
      loading: stockCounts.isPending,
      failed: stockCounts.isError && !stockCounts.data,
      href: `${routes.adminInventory}?status=out`,
      severity: 'critical',
    },
    {
      id: 'low-stock',
      label: 'Low stock',
      hint: 'At or below their threshold',
      count: stockCounts.data?.low,
      loading: stockCounts.isPending,
      failed: stockCounts.isError && !stockCounts.data,
      href: `${routes.adminInventory}?status=low`,
      severity: 'warning',
    },
    {
      id: 'failed-payments',
      label: 'Failed payments',
      hint: 'Created in this period',
      count: paymentsSummary.data?.failedCount,
      loading: paymentsSummary.isPending,
      failed: paymentsSummary.isError && !paymentsSummary.data,
      href: `${routes.adminPayments}?status=Failed`,
      severity: 'critical',
    },
    {
      id: 'pending-payments',
      label: 'Pending payments',
      hint: 'Created in this period',
      count: paymentsSummary.data?.pendingCount,
      loading: paymentsSummary.isPending,
      failed: paymentsSummary.isError && !paymentsSummary.data,
      href: `${routes.adminPayments}?status=Pending`,
      severity: 'warning',
    },
    {
      id: 'orders-awaiting',
      label: 'Orders awaiting action',
      hint: 'Paid or processing, not shipped yet. Any date',
      count: ordersAttention.data?.count,
      loading: ordersAttention.isPending,
      failed: ordersAttention.isError && !ordersAttention.data,
      href: `${routes.adminOrders}?status=Paid`,
      severity: 'warning',
    },
    {
      id: 'new-customers',
      label: 'New customers',
      hint: 'Registered in this period',
      count: newCustomers.data?.count,
      loading: newCustomers.isPending,
      failed: newCustomers.isError && !newCustomers.data,
      severity: 'info',
    },
  ];

  const loaded = rows.every((r) => !r.loading && !r.failed);
  const nothingToDo = loaded && rows.filter((r) => r.severity !== 'info').every((r) => r.count === 0);
  const waitingOrders = ordersAttention.data?.items ?? [];
  const problemPayments = paymentsAttention.data?.items ?? [];

  return (
    <Card data-testid="attention-list" className="min-w-0">
      <CardHeader>
        <CardTitle>Needs attention</CardTitle>
      </CardHeader>
      <CardContent className="space-y-4">
        {nothingToDo && (
          <p className="text-sm text-muted-foreground" data-testid="attention-empty">
            Nothing needs attention right now.
          </p>
        )}

        <ul className="divide-y">
          {rows.map((row) => (
            <AttentionRow key={row.id} {...row} />
          ))}
        </ul>

        {waitingOrders.length > 0 && (
          <div className="space-y-2" data-testid="attention-orders">
            <h3 className="text-sm font-medium">Oldest orders awaiting action</h3>
            <ul className="space-y-1">
              {waitingOrders.map((order) => (
                <li key={order.id}>
                  <Link
                    href={routes.adminOrderDetail(order.id)}
                    className="flex flex-wrap items-center justify-between gap-x-3 gap-y-0.5 rounded-md px-2 py-1.5 text-sm hover:bg-muted"
                  >
                    <span className="font-mono text-xs">#{order.id.slice(0, 8)}</span>
                    <span className="text-xs text-muted-foreground">
                      {ORDER_STATUS_LABELS[order.status] ?? order.status} · {formatDate(order.createdAt)}
                    </span>
                    <span>{formatCurrency(order.totalAmount, order.currency)}</span>
                  </Link>
                </li>
              ))}
            </ul>
          </div>
        )}

        {problemPayments.length > 0 && (
          <div className="space-y-2" data-testid="attention-payments">
            <h3 className="text-sm font-medium">Latest failed or pending payments</h3>
            <ul className="space-y-1">
              {problemPayments.map((payment) => (
                <li key={payment.id}>
                  <Link
                    href={routes.adminOrderDetail(payment.orderId)}
                    className="flex flex-wrap items-center justify-between gap-x-3 gap-y-0.5 rounded-md px-2 py-1.5 text-sm hover:bg-muted"
                  >
                    <span className="font-mono text-xs">Order #{payment.orderId.slice(0, 8)}</span>
                    <span className="text-xs text-muted-foreground">
                      {payment.status} · {formatDate(payment.createdAt)}
                    </span>
                    <span>{formatCurrency(payment.amount, payment.currency)}</span>
                  </Link>
                </li>
              ))}
            </ul>
          </div>
        )}
      </CardContent>
    </Card>
  );
}

function AttentionRow({ id, label, hint, count, loading, failed, href, severity }: RowSpec) {
  const body = (
    <>
      <span className="min-w-0">
        <span className="block text-sm font-medium">{label}</span>
        {hint && <span className="block text-xs text-muted-foreground">{hint}</span>}
      </span>
      <span className="flex shrink-0 items-center gap-2">
        {loading ? (
          <Skeleton className="h-5 w-8" />
        ) : failed || count === undefined ? (
          <span className="text-xs text-muted-foreground">Unavailable</span>
        ) : (
          <Badge
            variant={count > 0 && severity === 'critical' ? 'destructive' : 'secondary'}
            className={cn(count > 0 && severity === 'warning' && 'bg-amber-100 text-amber-800 dark:bg-amber-900/40 dark:text-amber-200')}
            data-testid={`attention-${id}-count`}
          >
            {count.toLocaleString('en-US')}
          </Badge>
        )}
        {href && <ChevronRight className="h-4 w-4 text-muted-foreground" aria-hidden />}
      </span>
    </>
  );

  return (
    <li data-testid={`attention-${id}`}>
      {href ? (
        <Link href={href} className="flex items-center justify-between gap-3 rounded-md px-2 py-2.5 hover:bg-muted">
          {body}
        </Link>
      ) : (
        <div className="flex items-center justify-between gap-3 px-2 py-2.5">{body}</div>
      )}
    </li>
  );
}
