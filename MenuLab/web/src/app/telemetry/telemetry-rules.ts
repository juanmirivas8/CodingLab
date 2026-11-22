/** Pure rules for browser telemetry, kept apart from the lazily loaded SDK so they are cheap to test. */

/** Only same-origin /api calls are traced (and get a traceparent header); everything else, including /otlp, is ignored. */
export function isTracedRequest(url: string, origin: string): boolean {
  try {
    const target = new URL(url, origin);
    return target.origin === origin && target.pathname.startsWith('/api/');
  } catch {
    return false;
  }
}

/** Audience and Location of a page, from its path: /admin → staff, /v/{slug} → guest at that Location. */
export function pageContext(path: string): Record<string, string> {
  if (path.startsWith('/admin')) return { 'menulab.audience': 'staff' };
  const guest = /^\/v\/([^/?#]+)/.exec(path);
  if (guest) return { 'menulab.audience': 'guest', 'menulab.location.slug': decodeURIComponent(guest[1]) };
  return { 'menulab.audience': 'anonymous' };
}

const EMAIL = /[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}/g;

/** Error details without personal data: email-like text is redacted, and only the path (no query string) is kept. */
export function describeError(error: unknown, location: { pathname: string }): Record<string, string> {
  const err = error instanceof Error ? error : new Error(String(error));
  return {
    'exception.type': err.name,
    'exception.message': err.message.replace(EMAIL, '[redacted]'),
    'exception.stacktrace': (err.stack ?? '').replace(EMAIL, '[redacted]').slice(0, 4000),
    'url.path': location.pathname,
    ...pageContext(location.pathname),
  };
}

/** The server's trace context from <meta name="traceparent">, so browser spans join the server-rendered page's trace. */
export function serverTraceparent(doc: Document): string | null {
  return doc.querySelector('meta[name="traceparent"]')?.getAttribute('content') ?? null;
}
