'use client';

import type { UseQueryResult } from '@tanstack/react-query';
import { SearchX, Search } from 'lucide-react';
import { EmptyState } from '@/components/shared/empty-state';
import { ErrorFallback } from '@/components/shared/error-fallback';
import { Badge } from '@/components/ui/badge';
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table';
import type { SearchTerm, TopSearches } from '@/lib/api/traffic';
import { cn } from '@/lib/utils';

const SOURCE_LABELS: Record<SearchTerm['source'], string> = {
  search: 'Search',
  assistant: 'Assistant',
};

interface TopSearchesTableProps {
  searches: UseQueryResult<TopSearches>;
}

export function TopSearchesTable({ searches }: TopSearchesTableProps) {
  const items = searches.data?.items ?? [];
  const zeroResults = searches.data?.zeroResultQueries ?? [];

  return (
    <Card data-testid="top-searches-card" className="min-w-0">
      <CardHeader>
        <CardTitle>What shoppers look for</CardTitle>
        <CardDescription>Search and assistant questions, as typed and normalized.</CardDescription>
      </CardHeader>
      <CardContent className="space-y-6" aria-busy={searches.isFetching}>
        {searches.isPending ? (
          <div className="space-y-2">
            {Array.from({ length: 5 }).map((_, i) => (
              <Skeleton key={i} className="h-9 w-full" />
            ))}
          </div>
        ) : searches.isError && !searches.data ? (
          <ErrorFallback
            title="Could not load searches"
            message="Search activity is unavailable right now."
            onRetry={() => searches.refetch()}
          />
        ) : (
          <div className={cn('space-y-6', searches.isPlaceholderData && 'opacity-60 transition-opacity')}>
            <section aria-labelledby="top-searches-heading" className="space-y-2">
              <h3 id="top-searches-heading" className="text-sm font-medium">
                Most frequent
              </h3>
              {items.length === 0 ? (
                <EmptyState
                  icon={<Search className="h-10 w-10" />}
                  title="No searches in this period"
                  description="Search terms appear here once shoppers use search or the assistant."
                />
              ) : (
                <TermsTable testId="top-searches-table" rowTestId="top-search-row" terms={items} />
              )}
            </section>

            <section aria-labelledby="zero-results-heading" className="space-y-2">
              <h3 id="zero-results-heading" className="text-sm font-medium">
                Searches with no results
              </h3>
              {zeroResults.length === 0 ? (
                <EmptyState
                  icon={<SearchX className="h-10 w-10" />}
                  title="Every search found something"
                  description="Terms that return nothing show up here, so you can see what is missing from the catalog."
                />
              ) : (
                <TermsTable testId="zero-results-table" rowTestId="zero-result-row" terms={zeroResults} />
              )}
            </section>
          </div>
        )}
      </CardContent>
    </Card>
  );
}

function TermsTable({ terms, testId, rowTestId }: { terms: SearchTerm[]; testId: string; rowTestId: string }) {
  return (
    <Table data-testid={testId}>
      <TableHeader>
        <TableRow>
          <TableHead>Query</TableHead>
          <TableHead>From</TableHead>
          <TableHead className="text-right">Times</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {terms.map((term) => (
          <TableRow key={`${term.source}-${term.query}`} data-testid={rowTestId}>
            <TableCell className="max-w-[9rem] whitespace-normal break-words font-medium sm:max-w-xs">
              {term.query}
            </TableCell>
            <TableCell>
              <Badge variant="outline">{SOURCE_LABELS[term.source] ?? term.source}</Badge>
            </TableCell>
            <TableCell className="text-right">{term.count.toLocaleString('en-US')}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}