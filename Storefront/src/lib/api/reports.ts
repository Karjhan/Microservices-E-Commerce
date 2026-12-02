import { apiGet, buildQueryString } from './client';
import { listInventory } from './inventory';
import type { DateRange } from '@/lib/period';
import type { OrderStatus } from '@/types/order';
import type { PaymentMethod, PaymentStatus } from '@/types/payment';

export type BestSellerSort = 'units' | 'revenue';

export interface StatusCount {
  status: OrderStatus;
  count: number;
}

export interface SalesFigures {
  from: string;
  to: string;
  grossRevenue: number;
  orderCount: number;
  averageOrderValue: number;
  ordersByStatus: StatusCount[];
}

export interface SalesSummary extends SalesFigures {
  currency: string;
  previous: SalesFigures | null;
}

export interface RevenuePoint {
  date: string;
  revenue: number;
  orderCount: number;
}

export interface RevenueSeries {
  from: string;
  to: string;
  bucket: 'day';
  points: RevenuePoint[];
}

export interface BestSeller {
  productId: string;
  productName: string;
  units: number;
  revenue: number;
}

export interface BestSellers {
  from: string;
  to: string;
  sortBy: BestSellerSort;
  items: BestSeller[];
}

export interface AttentionOrder {
  id: string;
  createdAt: string;
  status: OrderStatus;
  totalAmount: number;
  currency: string;
  recipientEmail: string | null;
}

export interface AttentionOrders {
  count: number;
  items: AttentionOrder[];
}

export interface PaymentsFigures {
  from: string;
  to: string;
  refundedAmount: number;
  failedCount: number;
  pendingCount: number;
}

export interface PaymentsSummary extends PaymentsFigures {
  previous: PaymentsFigures | null;
}

export interface AttentionPayment {
  id: string;
  orderId: string;
  amount: number;
  currency: string;
  status: PaymentStatus;
  method: PaymentMethod;
  failureReason: string | null;
  createdAt: string;
}

export interface AttentionPayments {
  items: AttentionPayment[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface NewCustomers {
  from: string;
  to: string;
  count: number;
}

export interface StockCounts {
  low: number;
  out: number;
}

export async function getSalesSummary(range: DateRange): Promise<SalesSummary> {
  return apiGet<SalesSummary>(`/orders/admin/reports/summary${buildQueryString({ ...range, compare: 'previous' })}`);
}

export async function getRevenueSeries(range: DateRange): Promise<RevenueSeries> {
  return apiGet<RevenueSeries>(`/orders/admin/reports/revenue-series${buildQueryString({ ...range, bucket: 'day' })}`);
}

export async function getBestSellers(range: DateRange, sortBy: BestSellerSort, limit = 10): Promise<BestSellers> {
  return apiGet<BestSellers>(`/orders/admin/reports/best-sellers${buildQueryString({ ...range, sortBy, limit })}`);
}

export async function getOrdersAttention(limit = 5): Promise<AttentionOrders> {
  return apiGet<AttentionOrders>(`/orders/admin/attention${buildQueryString({ limit })}`);
}

export async function getPaymentsSummary(range: DateRange): Promise<PaymentsSummary> {
  return apiGet<PaymentsSummary>(`/payments/admin/reports/summary${buildQueryString({ ...range, compare: 'previous' })}`);
}

export async function getPaymentsAttention(range: DateRange, pageSize = 5): Promise<AttentionPayments> {
  return apiGet<AttentionPayments>(`/payments/admin/attention${buildQueryString({ ...range, page: 1, pageSize })}`);
}

export async function getNewCustomers(range: DateRange): Promise<NewCustomers> {
  return apiGet<NewCustomers>(`/auth/admin/stats/new-customers${buildQueryString({ ...range })}`);
}

export async function getStockCounts(): Promise<StockCounts> {
  const [low, out] = await Promise.all([
    listInventory({ status: 'low', page: 1, pageSize: 1 }),
    listInventory({ status: 'out', page: 1, pageSize: 1 }),
  ]);
  return { low: low.totalCount, out: out.totalCount };
}
