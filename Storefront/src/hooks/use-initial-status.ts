'use client';

import { useSearchParams } from 'next/navigation';

export function useInitialStatus<T extends string>(allowed: readonly T[]): T | undefined {
  const raw = useSearchParams().get('status');
  return allowed.find((value) => value === raw);
}
