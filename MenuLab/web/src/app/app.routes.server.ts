import { RenderMode, ServerRoute } from '@angular/ssr';

/** Per-route render modes (D7). */
export const serverRoutes: ServerRoute[] = [
  // Public pages: static content, prerendered at build time.
  { path: '', renderMode: RenderMode.Prerender },
  { path: 'signup', renderMode: RenderMode.Prerender },
  // Back office: behind staff sign-in, rendered in the browser only.
  { path: 'admin', renderMode: RenderMode.Client },
  { path: 'admin/**', renderMode: RenderMode.Client },
  // Guest pages opened from a QR code: rendered on the server for a fast first paint.
  { path: 'v/**', renderMode: RenderMode.Server },
  { path: 'guest/**', renderMode: RenderMode.Client },
  { path: '**', renderMode: RenderMode.Server },
];
