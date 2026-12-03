import { API_BASE_URL } from '@/lib/api/client';
import { getSessionKey } from './session-key';

export type TrackedEventType = 'page_view' | 'search' | 'assistant';

export type TrackingMode = 'off' | 'pending' | 'on';

export interface TrackedEvent {
  type: TrackedEventType;
  occurredAt: string;
  sessionKey: string;
  path?: string;
  query?: string;
  resultCount?: number;
}

export const MAX_BATCH_SIZE = 20;
export const FLUSH_INTERVAL_MS = 10_000;
const MAX_PENDING_EVENTS = 100;
const MAX_QUERY_LENGTH = 200;
const REPEAT_QUERY_WINDOW_MS = 60_000;
const DUPLICATE_PAGE_VIEW_WINDOW_MS = 1_000;

const INGEST_URL = `${API_BASE_URL}/analytics/events`;

let mode: TrackingMode = 'off';
let queue: TrackedEvent[] = [];
let timer: ReturnType<typeof setTimeout> | null = null;
let listenersAttached = false;
let lastPageView: { path: string; at: number } | null = null;
const recentQueries = new Map<string, number>();

export function stripPath(path: string): string {
  return path.split(/[?#]/)[0] || '/';
}

export function normalizeQuery(query: string): string {
  return query.trim().replace(/\s+/g, ' ').toLowerCase();
}

function clearTimer() {
  if (timer !== null) {
    clearTimeout(timer);
    timer = null;
  }
}

function send(batch: TrackedEvent[]) {
  if (batch.length === 0 || typeof fetch !== 'function') return;

  try {
    void fetch(INGEST_URL, {
      method: 'POST',
      headers: { 'Content-Type': 'text/plain;charset=UTF-8' },
      body: JSON.stringify({ events: batch }),
      keepalive: true,
      credentials: 'omit',
    }).catch(() => undefined);
  } catch {
    return;
  }
}

export function flush() {
  clearTimer();
  if (mode !== 'on' || queue.length === 0) return;

  const batch = queue.slice(0, MAX_BATCH_SIZE);
  queue = queue.slice(MAX_BATCH_SIZE);
  send(batch);

  if (queue.length > 0) flush();
}

function attachListeners() {
  if (listenersAttached || typeof window === 'undefined') return;
  listenersAttached = true;

  window.addEventListener('pagehide', flush);
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'hidden') flush();
  });
}

function scheduleFlush() {
  if (timer === null) {
    timer = setTimeout(flush, FLUSH_INTERVAL_MS);
  }
}

/**
 * `pending` holds events back while it is still unknown whether the visitor is an administrator;
 * `on` sends them; `off` discards them.
 */
export function setTrackingMode(next: TrackingMode) {
  mode = next;

  if (next === 'off') {
    queue = [];
    clearTimer();
    return;
  }

  attachListeners();

  if (next === 'on' && queue.length > 0) {
    if (queue.length >= MAX_BATCH_SIZE) {
      flush();
    } else {
      scheduleFlush();
    }
  }
}

function enqueue(event: Omit<TrackedEvent, 'occurredAt' | 'sessionKey'>) {
  if (mode === 'off' || typeof window === 'undefined') return;

  if (queue.length >= MAX_PENDING_EVENTS) queue.shift();

  queue.push({
    ...event,
    occurredAt: new Date().toISOString(),
    sessionKey: getSessionKey(),
  });

  if (mode !== 'on') return;

  if (queue.length >= MAX_BATCH_SIZE) {
    flush();
    return;
  }

  scheduleFlush();
}

export function trackPageView(path: string) {
  const stripped = stripPath(path);
  const now = Date.now();
  if (lastPageView && lastPageView.path === stripped && now - lastPageView.at < DUPLICATE_PAGE_VIEW_WINDOW_MS) return;
  lastPageView = { path: stripped, at: now };
  enqueue({ type: 'page_view', path: stripped });
}

function trackQuery(type: 'search' | 'assistant', query: string, resultCount: number) {
  const normalized = normalizeQuery(query);
  if (!normalized || normalized.length > MAX_QUERY_LENGTH) return;

  const key = `${type}:${normalized}`;
  const now = Date.now();
  const last = recentQueries.get(key);
  if (last !== undefined && now - last < REPEAT_QUERY_WINDOW_MS) return;
  recentQueries.set(key, now);

  enqueue({ type, query: normalized, resultCount: Math.max(0, Math.floor(resultCount)) });
}

export function trackSearch(query: string, resultCount: number) {
  trackQuery('search', query, resultCount);
}

export function trackAssistantQuestion(question: string, sourceCount: number) {
  trackQuery('assistant', question, sourceCount);
}