'use client';

import { useQuery } from '@tanstack/react-query';
import { trackSearch } from '@/lib/analytics/tracker';
import { search } from '@/lib/api/search';
import { queryKeys } from '@/lib/constants';
import type { SearchFilters } from '@/types/search';

export function useSearch(query: string, filters: SearchFilters = {}, limit = 10) {
  return useQuery({
    queryKey: queryKeys.search.results(query, { ...filters, limit }),
    queryFn: async () => {
      const response = await search({ query, filters, limit });
      trackSearch(query, response.results?.length ?? 0);
      return response;
    },
    enabled: query.length > 0,
    staleTime: 30 * 1000,
  });
}
