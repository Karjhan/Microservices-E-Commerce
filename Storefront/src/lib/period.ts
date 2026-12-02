export const STORE_TIME_ZONE = process.env.NEXT_PUBLIC_STORE_TIME_ZONE || 'Europe/Bucharest';

export const MAX_PERIOD_DAYS = 366;

export type PeriodPreset = 'today' | '7d' | '30d' | 'custom';

export interface DateRange {
  from: string;
  to: string;
}

export const PERIOD_PRESETS: { value: Exclude<PeriodPreset, 'custom'>; label: string }[] = [
  { value: 'today', label: 'Today' },
  { value: '7d', label: 'Last 7 days' },
  { value: '30d', label: 'Last 30 days' },
];

const DAY_PATTERN = /^\d{4}-\d{2}-\d{2}$/;
const MS_PER_DAY = 24 * 60 * 60 * 1000;

function toUtcMs(day: string): number {
  const [year, month, date] = day.split('-').map(Number);
  return Date.UTC(year, month - 1, date);
}

export function isValidDay(day: string): boolean {
  if (!DAY_PATTERN.test(day)) return false;
  const ms = toUtcMs(day);
  return new Date(ms).toISOString().slice(0, 10) === day;
}

export function addDays(day: string, days: number): string {
  return new Date(toUtcMs(day) + days * MS_PER_DAY).toISOString().slice(0, 10);
}

export function daysInRange({ from, to }: DateRange): number {
  return Math.round((toUtcMs(to) - toUtcMs(from)) / MS_PER_DAY) + 1;
}

export function todayInStoreZone(now: Date = new Date(), timeZone: string = STORE_TIME_ZONE): string {
  return new Intl.DateTimeFormat('en-CA', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).format(now);
}

export function presetRange(
  preset: Exclude<PeriodPreset, 'custom'>,
  now: Date = new Date(),
  timeZone: string = STORE_TIME_ZONE
): DateRange {
  const today = todayInStoreZone(now, timeZone);
  switch (preset) {
    case 'today':
      return { from: today, to: today };
    case '7d':
      return { from: addDays(today, -6), to: today };
    case '30d':
      return { from: addDays(today, -29), to: today };
  }
}

export function validateRange({ from, to }: DateRange): string | null {
  if (!from || !to) return 'Choose both a start and an end date.';
  if (!isValidDay(from) || !isValidDay(to)) return 'Enter valid dates.';
  if (to < from) return 'The end date must not be before the start date.';
  if (daysInRange({ from, to }) > MAX_PERIOD_DAYS) {
    return `The period can be at most ${MAX_PERIOD_DAYS} days.`;
  }
  return null;
}

export function previousRange(range: DateRange): DateRange {
  const days = daysInRange(range);
  return { from: addDays(range.from, -days), to: addDays(range.from, -1) };
}

export function formatDay(day: string, options: Intl.DateTimeFormatOptions = {}): string {
  return new Intl.DateTimeFormat('en-US', {
    month: 'short',
    day: 'numeric',
    year: 'numeric',
    ...options,
    timeZone: 'UTC',
  }).format(new Date(toUtcMs(day)));
}

export function formatRange({ from, to }: DateRange): string {
  return from === to ? formatDay(from) : `${formatDay(from)} – ${formatDay(to)}`;
}
