import { apiGet, buildQueryString } from './client';
import type { DateRange } from '@/lib/period';

export type SearchSource = 'search' | 'assistant';

export interface TrafficFigures {
  visits: number;
  uniqueVisitors: number;
  pageViews: number;
}

export interface TrafficSummary extends TrafficFigures {
  from: string;
  to: string;
  previous: TrafficFigures | null;
}

export interface TrafficPoint {
  date: string;
  visits: number;
  pageViews: number;
}

export interface PageViewsSeries {
  from: string;
  to: string;
  bucket: 'day';
  points: TrafficPoint[];
}

export interface ProductViews {
  productId: string;
  views: number;
}

export interface TopProducts {
  from: string;
  to: string;
  items: ProductViews[];
}

export interface SearchTerm {
  query: string;
  source: SearchSource;
  count: number;
}

export interface TopSearches {
  from: string;
  to: string;
  items: SearchTerm[];
  zeroResultQueries: SearchTerm[];
}

export async function getTrafficSummary(range: DateRange): Promise<TrafficSummary> {
  return apiGet<TrafficSummary>(`/analytics/admin/traffic/summary${buildQueryString({ ...range, compare: 'previous' })}`);
}

export async function getPageViewsSeries(range: DateRange): Promise<PageViewsSeries> {
  return apiGet<PageViewsSeries>(`/analytics/admin/traffic/page-views-series${buildQueryString({ ...range, bucket: 'day' })}`);
}

export async function getTopProducts(range: DateRange, limit = 10): Promise<TopProducts> {
  return apiGet<TopProducts>(`/analytics/admin/traffic/top-products${buildQueryString({ ...range, limit })}`);
}

export async function getTopSearches(range: DateRange, limit = 10): Promise<TopSearches> {
  return apiGet<TopSearches>(`/analytics/admin/traffic/top-searches${buildQueryString({ ...range, limit })}`);
}