import type { OrderStatus } from '@/types/order';

export function percentChange(current: number, previous: number): number | null {
  if (previous === 0) return null;
  return ((current - previous) / previous) * 100;
}

export function formatPercent(value: number): string {
  const rounded = Math.round(value * 10) / 10;
  const sign = rounded > 0 ? '+' : '';
  return `${sign}${rounded.toFixed(1)}%`;
}

export const ORDER_STATUS_LABELS: Record<OrderStatus, string> = {
  PendingPayment: 'Pending payment',
  Paid: 'Paid',
  Processing: 'Processing',
  Shipped: 'Shipped',
  Delivered: 'Delivered',
  Cancelled: 'Cancelled',
  PaymentFailed: 'Payment failed',
};

export const ORDER_STATUS_COLORS: Record<OrderStatus, string> = {
  PendingPayment: '#f59e0b',
  Paid: '#3b82f6',
  Processing: '#6366f1',
  Shipped: '#14b8a6',
  Delivered: '#22c55e',
  Cancelled: '#9ca3af',
  PaymentFailed: '#ef4444',
};
