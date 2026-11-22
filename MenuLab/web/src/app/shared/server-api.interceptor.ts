import { HttpInterceptorFn } from '@angular/common/http';
import { PLATFORM_ID, REQUEST, inject } from '@angular/core';
import { isPlatformServer } from '@angular/common';
import { SERVER_TRACE_HEADERS } from './trace-headers';

type NodeGlobal = { process?: { env: Record<string, string | undefined> } };

/**
 * During server-side rendering, sends `/api/...` calls straight to the .NET API (MENULAB_API_URL) and forwards the
 * visitor's cookies, so server-rendered guest pages see the same session as the browser. In the browser it does nothing:
 * `/api` is same-origin there.
 */
export const serverApiInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/') || !isPlatformServer(inject(PLATFORM_ID))) {
    return next(req);
  }
  const apiBase = (globalThis as NodeGlobal).process?.env['MENULAB_API_URL'] ?? 'http://localhost:5280';
  const cookie = inject(REQUEST, { optional: true })?.headers.get('cookie');
  const trace = inject(SERVER_TRACE_HEADERS, { optional: true })?.() ?? {};
  return next(req.clone({ url: `${apiBase}${req.url}`, setHeaders: { ...trace, ...(cookie ? { cookie } : {}) } }));
};
