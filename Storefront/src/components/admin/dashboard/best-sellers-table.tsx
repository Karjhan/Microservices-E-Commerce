'use client';

import type { UseQueryResult } from '@tanstack/react-query';
import { Trophy } from 'lucide-react';
import Link from 'next/link';
import { EmptyState } from '@/components/shared/empty-state';
import { ErrorFallback } from '@/components/shared/error-fallback';
import { Button } from '@/components/ui/button';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import type { BestSellerSort, BestSellers } from '@/lib/api/reports';
import { routes } from '@/lib/constants';
import { cn, formatCurrency } from '@/lib/utils';

const SORT_OPTIONS: { value: BestSellerSort; label: string }[] = [
  { value: 'units', label: 'By units' },
  { value: 'revenue', label: 'By revenue' },
];

interface BestSellersTableProps {
  bestSellers: UseQueryResult<BestSellers>;
  sortBy: BestSellerSort;
  onSortChange: (sort: BestSellerSort) => void;
  currency: string;
}

export function BestSellersTable({ bestSellers, sortBy, onSortChange, currency }: BestSellersTableProps) {
  const items = bestSellers.data?.items ?? [];

  return (
    <Card data-testid="best-sellers-card" className="min-w-0">
      <CardHeader className="gap-3 sm:flex sm:flex-row sm:items-center sm:justify-between">
        <CardTitle>Best sellers</CardTitle>
        <div role="group" aria-label="Rank best sellers" className="flex gap-2">
          {SORT_OPTIONS.map((option) => (
            <Button
              key={option.value}
              type="button"
              size="sm"
              variant={sortBy === option.value ? 'default' : 'outline'}
              aria-pressed={sortBy === option.value}
              onClick={() => onSortChange(option.value)}
            >
              {option.label}
            </Button>
          ))}
        </div>
      </CardHeader>
      <CardContent aria-busy={bestSellers.isFetching}>
        {bestSellers.isPending ? (
          <div className="space-y-2">
            {Array.from({ length: 5 }).map((_, i) => (
              <Skeleton key={i} className="h-9 w-full" />
            ))}
          </div>
        ) : bestSellers.isError && !bestSellers.data ? (
          <ErrorFallback
            title="Could not load best sellers"
            message="The ranking is unavailable right now."
            onRetry={() => bestSellers.refetch()}
          />
        ) : items.length === 0 ? (
          <EmptyState
            icon={<Trophy className="h-10 w-10" />}
            title="No products sold in this period"
            description="The most popular products appear here once orders come in."
          />
        ) : (
          <div className={cn(bestSellers.isPlaceholderData && 'opacity-60 transition-opacity')}>
            <Table data-testid="best-sellers-table">
              <TableHeader>
                <TableRow>
                  <TableHead className="w-6 px-1">#</TableHead>
                  <TableHead>Product</TableHead>
                  <TableHead className="text-right">Units</TableHead>
                  <TableHead className="text-right">Revenue</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {items.map((item, index) => (
                  <TableRow key={item.productId} data-testid="best-seller-row">
                    <TableCell className="px-1 text-muted-foreground">{index + 1}</TableCell>
                    <TableCell className="max-w-[8rem] whitespace-normal break-words font-medium sm:max-w-xs">
                      <Link href={routes.adminProductEdit(item.productId)} className="hover:underline">
                        {item.productName}
                      </Link>
                    </TableCell>
                    <TableCell className="text-right" data-testid="best-seller-units">
                      {item.units.toLocaleString('en-US')}
                    </TableCell>
                    <TableCell className="text-right" data-testid="best-seller-revenue">
                      {formatCurrency(item.revenue, currency)}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </div>
        )}
      </CardContent>
    </Card>
  );
}
