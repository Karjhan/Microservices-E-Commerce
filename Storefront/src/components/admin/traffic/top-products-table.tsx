'use client';

import { Eye } from 'lucide-react';
import Link from 'next/link';
import { EmptyState } from '@/components/shared/empty-state';
import { ErrorFallback } from '@/components/shared/error-fallback';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import type { ProductInterestRow, useProductInterest } from '@/hooks/queries/use-traffic';
import { routes } from '@/lib/constants';
import { cn } from '@/lib/utils';

type ProductInterest = ReturnType<typeof useProductInterest>;

interface TopProductsTableProps {
  interest: ProductInterest;
}

export function TopProductsTable({ interest }: TopProductsTableProps) {
  const { topProducts, unitsSold, rows } = interest;

  return (
    <Card data-testid="top-products-card" className="min-w-0">
      <CardHeader>
        <CardTitle>Most viewed products</CardTitle>
        <CardDescription>Page views next to units sold in the same period.</CardDescription>
      </CardHeader>
      <CardContent aria-busy={topProducts.isFetching}>
        {topProducts.isPending ? (
          <div className="space-y-2">
            {Array.from({ length: 5 }).map((_, i) => (
              <Skeleton key={i} className="h-9 w-full" />
            ))}
          </div>
        ) : topProducts.isError && !topProducts.data ? (
          <ErrorFallback
            title="Could not load product views"
            message="The ranking is unavailable right now."
            onRetry={() => topProducts.refetch()}
          />
        ) : rows.length === 0 ? (
          <EmptyState
            icon={<Eye className="h-10 w-10" />}
            title="No product views in this period"
            description="The most viewed products appear here once shoppers open product pages."
          />
        ) : (
          <div className={cn(topProducts.isPlaceholderData && 'opacity-60 transition-opacity')}>
            <Table data-testid="top-products-table">
              <TableHeader>
                <TableRow>
                  <TableHead className="w-6 px-1">#</TableHead>
                  <TableHead>Product</TableHead>
                  <TableHead className="text-right">Views</TableHead>
                  <TableHead className="text-right">Units sold</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {rows.map((row, index) => (
                  <ProductRow key={row.productId} row={row} index={index} salesUnavailable={unitsSold.isError && !unitsSold.data} />
                ))}
              </TableBody>
            </Table>
          </div>
        )}
      </CardContent>
    </Card>
  );
}

function ProductRow({
  row,
  index,
  salesUnavailable,
}: {
  row: ProductInterestRow;
  index: number;
  salesUnavailable: boolean;
}) {
  return (
    <TableRow data-testid="top-product-row">
      <TableCell className="px-1 text-muted-foreground">{index + 1}</TableCell>
      <TableCell className="max-w-[8rem] whitespace-normal break-words font-medium sm:max-w-xs">
        <Link href={routes.adminProductEdit(row.productId)} className="hover:underline">
          {row.name ?? 'Unnamed product'}
        </Link>
      </TableCell>
      <TableCell className="text-right" data-testid="top-product-views">
        {row.views.toLocaleString('en-US')}
      </TableCell>
      <TableCell className="text-right" data-testid="top-product-units">
        {salesUnavailable ? '–' : row.unitsSold.toLocaleString('en-US')}
      </TableCell>
    </TableRow>
  );
}