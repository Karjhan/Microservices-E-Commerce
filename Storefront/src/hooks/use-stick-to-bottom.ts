'use client';

import { useCallback, useRef } from 'react';

export const STICK_THRESHOLD_PX = 48;

export function useStickToBottom<T extends HTMLElement>(threshold: number = STICK_THRESHOLD_PX) {
  const ref = useRef<T | null>(null);
  const stuck = useRef(true);

  const onScroll = useCallback(() => {
    const el = ref.current;
    if (!el) return;
    stuck.current = el.scrollHeight - el.scrollTop - el.clientHeight <= threshold;
  }, [threshold]);

  const scrollToBottom = useCallback((behavior: ScrollBehavior = 'auto') => {
    const el = ref.current;
    stuck.current = true;
    if (!el) return;
    el.scrollTo({ top: el.scrollHeight, behavior });
  }, []);

  const followIfStuck = useCallback(() => {
    const el = ref.current;
    if (!el || !stuck.current) return;
    el.scrollTo({ top: el.scrollHeight });
  }, []);

  return { ref, onScroll, scrollToBottom, followIfStuck };
}
