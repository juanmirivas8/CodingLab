/**
 * Deny list (D12) shared by the web server's exporters: attribute keys that may hold personal data and values that
 * look like email addresses never leave the process.
 */
const DENIED_PREFIXES = ['enduser.', 'http.request.header.', 'http.response.header.'];
const DENIED_KEYS = new Set(['client.address', 'client.port', 'user_agent.original', 'http.user_agent', 'network.peer.address', 'network.peer.port', 'user.email', 'user.name']);
const EMAIL = /[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}/g;
const QUERY = /\?[^#\s]+/g;
export const REDACTED = '[redacted]';

export function isDeniedKey(key: string): boolean {
  return DENIED_KEYS.has(key) || DENIED_PREFIXES.some((p) => key.startsWith(p));
}

export function scrubValue(key: string, value: unknown): unknown {
  if (typeof value !== 'string') return value;
  const withoutQuery = key === 'url.full' || key === 'url.query' || key === 'http.url' || key === 'location.href' ? value.replace(QUERY, `?${REDACTED}`) : value;
  return withoutQuery.replace(EMAIL, REDACTED);
}

export function scrubAttributes<T extends Record<string, unknown>>(attributes: T): T {
  const result: Record<string, unknown> = {};
  for (const [key, value] of Object.entries(attributes)) {
    if (!isDeniedKey(key)) result[key] = scrubValue(key, value);
  }
  return result as T;
}
