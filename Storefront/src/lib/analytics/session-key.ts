const STORAGE_KEY = 'analytics.session-key';

function generateKey(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID().replace(/-/g, '');
  }
  return Array.from({ length: 32 }, () => Math.floor(Math.random() * 16).toString(16)).join('');
}

let memoryKey: string | null = null;

export function getSessionKey(): string {
  if (typeof window === 'undefined') return '';

  try {
    const stored = window.sessionStorage.getItem(STORAGE_KEY);
    if (stored) return stored;

    const created = generateKey();
    window.sessionStorage.setItem(STORAGE_KEY, created);
    return created;
  } catch {
    memoryKey ??= generateKey();
    return memoryKey;
  }
}