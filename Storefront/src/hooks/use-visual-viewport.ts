'use client';

import { useEffect, useState } from 'react';

export interface VisualViewportBox {
  height: number;
  bottomInset: number;
}

export function useVisualViewport(enabled = true): VisualViewportBox | null {
  const [box, setBox] = useState<VisualViewportBox | null>(null);

  useEffect(() => {
    const viewport = typeof window === 'undefined' ? undefined : window.visualViewport;
    if (!enabled || !viewport) return;

    const update = () => {
      const layoutHeight = document.documentElement.clientHeight;
      setBox({
        height: viewport.height,
        bottomInset: Math.max(0, Math.round(layoutHeight - viewport.height - viewport.offsetTop)),
      });
    };

    update();
    viewport.addEventListener('resize', update);
    viewport.addEventListener('scroll', update);
    return () => {
      viewport.removeEventListener('resize', update);
      viewport.removeEventListener('scroll', update);
    };
  }, [enabled]);

  return enabled ? box : null;
}
