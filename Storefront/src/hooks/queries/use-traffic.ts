'use client';

import { keepPreviousData, useQueries, useQuery } from '@tanstack/react-query';
import { getBestSellers } from '@/lib/api/reports';
import { getAdminProduct } from '@/lib/api/products';
import { getPageViewsSeries, getTopProducts, getTopSearches, getTrafficSummary } from '@/lib/api/traffic';
import { queryKeys } from '@/lib/constants';
import type { DateRange } from '@/lib/period';

const STALE_TIME = 30 * 1000;
const UNITS_SOLD_LIMIT = 50;

export interface ProductInterestRow {
  productId: string;
  name: string | null;
  views: number;
  unitsSold: number;
}

export function useTraffic(range: DateRange) {
  const summary = useQuery({
    queryKey: queryKeys.traffic.summary(range),
    queryFn: () => getTrafficSummary(range),
    placeholderData: keepPreviousData,
    staleTime: STALE_TIME,
  });

  const series = useQuery({
    queryKey: queryKeys.traffic.series(range),
    queryFn: () => getPageViewsSeries(range),
    placeholderData: keepPreviousData,
    staleTime: STALE_TIME,
  });

  const topSearches = useQuery({
    queryKey: queryKeys.traffic.topSearches(range),
    queryFn: () => getTopSearches(range),
    placeholderData: keepPreviousData,
    staleTime: STALE_TIME,
  });

  return { summary, series, topSearches };
}

export function useProductInterest(range: DateRange) {
  const topProducts = useQuery({
    queryKey: queryKeys.traffic.topProducts(range),
    queryFn: () => getTopProducts(range),
    placeholderData: keepPreviousData,
    staleTime: STALE_TIME,
  });

  const unitsSold = useQuery({
    queryKey: queryKeys.traffic.unitsSold(range),
    queryFn: () => getBestSellers(range, 'units', UNITS_SOLD_LIMIT),
    placeholderData: keepPreviousData,
    staleTime: STALE_TIME,
  });

  const sellers = unitsSold.data?.items ?? [];
  const viewed = topProducts.data?.items ?? [];
  const unnamed = viewed.filter((item) => !sellers.some((s) => s.productId === item.productId));

  const names = useQueries({
    queries: unnamed.map((item) => ({
      queryKey: queryKeys.traffic.productName(item.productId),
      queryFn: async () => (await getAdminProduct(item.productId)).name,
      staleTime: 5 * 60 * 1000,
      retry: false,
    })),
  });

  const rows: ProductInterestRow[] = viewed.map((item) => {
    const seller = sellers.find((s) => s.productId === item.productId);
    const lookedUp = unnamed.findIndex((u) => u.productId === item.productId);
    return {
      productId: item.productId,
      name: seller?.productName ?? (lookedUp >= 0 ? names[lookedUp]?.data ?? null : null),
      views: item.views,
      unitsSold: seller?.units ?? 0,
    };
  });

  return { topProducts, unitsSold, rows };
}