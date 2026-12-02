'use client';

import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useCallback, useMemo, useState } from 'react';
import {
  getBestSellers,
  getNewCustomers,
  getOrdersAttention,
  getPaymentsAttention,
  getPaymentsSummary,
  getRevenueSeries,
  getSalesSummary,
  getStockCounts,
  type BestSellerSort,
} from '@/lib/api/reports';
import { queryKeys } from '@/lib/constants';
import { presetRange, type DateRange, type PeriodPreset } from '@/lib/period';

const STALE_TIME = 30 * 1000;

interface PeriodSelection {
  preset: PeriodPreset;
  custom: DateRange;
}

export function useDashboardPeriod(initial: Exclude<PeriodPreset, 'custom'> = '30d') {
  const [selection, setSelection] = useState<PeriodSelection>(() => ({
    preset: initial,
    custom: presetRange(initial),
  }));

  const range = useMemo<DateRange>(
    () => (selection.preset === 'custom' ? selection.custom : presetRange(selection.preset)),
    [selection]
  );

  const selectPreset = useCallback((preset: Exclude<PeriodPreset, 'custom'>) => {
    setSelection({ preset, custom: presetRange(preset) });
  }, []);

  const selectCustom = useCallback((custom: DateRange) => {
    setSelection({ preset: 'custom', custom });
  }, []);

  return { preset: selection.preset, range, selectPreset, selectCustom };
}

export function useDashboard(range: DateRange, bestSellerSort: BestSellerSort) {
  const summary = useQuery({
    queryKey: queryKeys.reports.summary(range),
    queryFn: () => getSalesSummary(range),
    placeholderData: keepPreviousData,
    staleTime: STALE_TIME,
  });

  const revenueSeries = useQuery({
    queryKey: queryKeys.reports.revenueSeries(range),
    queryFn: () => getRevenueSeries(range),
    placeholderData: keepPreviousData,
    staleTime: STALE_TIME,
  });

  const bestSellers = useQuery({
    queryKey: queryKeys.reports.bestSellers(range, bestSellerSort),
    queryFn: () => getBestSellers(range, bestSellerSort),
    placeholderData: keepPreviousData,
    staleTime: STALE_TIME,
  });

  const paymentsSummary = useQuery({
    queryKey: queryKeys.reports.paymentsSummary(range),
    queryFn: () => getPaymentsSummary(range),
    placeholderData: keepPreviousData,
    staleTime: STALE_TIME,
  });

  const ordersAttention = useQuery({
    queryKey: queryKeys.reports.ordersAttention(),
    queryFn: () => getOrdersAttention(),
    staleTime: STALE_TIME,
  });

  const paymentsAttention = useQuery({
    queryKey: queryKeys.reports.paymentsAttention(range),
    queryFn: () => getPaymentsAttention(range),
    placeholderData: keepPreviousData,
    staleTime: STALE_TIME,
  });

  const newCustomers = useQuery({
    queryKey: queryKeys.reports.newCustomers(range),
    queryFn: () => getNewCustomers(range),
    placeholderData: keepPreviousData,
    staleTime: STALE_TIME,
  });

  const stockCounts = useQuery({
    queryKey: queryKeys.reports.stockCounts(),
    queryFn: getStockCounts,
    staleTime: STALE_TIME,
  });

  return {
    summary,
    revenueSeries,
    bestSellers,
    paymentsSummary,
    ordersAttention,
    paymentsAttention,
    newCustomers,
    stockCounts,
  };
}
