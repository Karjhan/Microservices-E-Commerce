'use client';

import { usePathname } from 'next/navigation';
import { useEffect } from 'react';
import { setTrackingMode, trackPageView, type TrackingMode } from '@/lib/analytics/tracker';
import { useAuth } from '@/hooks/use-auth';

export function AnalyticsProvider() {
  const pathname = usePathname();
  const { isLoading, isAdmin } = useAuth();
  const mode: TrackingMode = isAdmin ? 'off' : isLoading ? 'pending' : 'on';
  const tracking = mode !== 'off';

  useEffect(() => {
    setTrackingMode(mode);
  }, [mode]);

  useEffect(() => () => setTrackingMode('off'), []);

  useEffect(() => {
    if (tracking && pathname) trackPageView(pathname);
  }, [tracking, pathname]);

  return null;
}