import { startTelemetry, traceRequests, currentTraceparent } from './server/telemetry';
startTelemetry(); // before the Angular server bootstraps

import {
  AngularNodeAppEngine,
  createNodeRequestHandler,
  isMainModule,
  writeResponseToNodeResponse,
} from '@angular/ssr/node';
import express from 'express';
import { join } from 'node:path';
import { createApiProxy } from './server/api-proxy';
import { createOtlpRelay } from './server/otlp-relay';

const browserDistFolder = join(import.meta.dirname, '../browser');

const app = express();
const angularApp = new AngularNodeAppEngine();

app.use(traceRequests);

/**
 * Browser telemetry relay: same-origin OTLP/HTTP from the web app, forwarded to the collector (MENULAB_OTLP_RELAY_TARGET).
 */
app.post('/otlp/v1/:signal', ...createOtlpRelay(process.env['MENULAB_OTLP_RELAY_TARGET'], process.env['MENULAB_PUBLIC_ORIGIN']));

/**
 * Same-origin API: `/api/**` is proxied to the .NET API (MENULAB_API_URL, default http://localhost:5280).
 */
app.use('/api', createApiProxy());

/**
 * Serve static files from /browser
 */
app.use(
  express.static(browserDistFolder, {
    maxAge: '1y',
    index: false,
    redirect: false,
  }),
);

/**
 * Handle all other requests by rendering the Angular application.
 */
app.use((req, res, next) => {
  angularApp
    .handle(req)
    .then(async (response) => {
      if (!response) return next();
      return writeResponseToNodeResponse(await withTraceparent(response), res);
    })
    .catch(next);
});

/** Adds <meta name="traceparent"> to rendered HTML so the browser's document-load span joins the server trace. */
async function withTraceparent(response: Response): Promise<Response> {
  const traceparent = currentTraceparent();
  if (!traceparent || !response.headers.get('content-type')?.includes('text/html')) return response;
  const html = (await response.text()).replace('<head>', `<head><meta name="traceparent" content="${traceparent}">`);
  const headers = new Headers(response.headers);
  headers.delete('content-length');
  return new Response(html, { status: response.status, statusText: response.statusText, headers });
}

/**
 * Start the server if this module is the main entry point, or it is ran via PM2.
 * The server listens on the port defined by the `PORT` environment variable, or defaults to 4280.
 */
if (isMainModule(import.meta.url) || process.env['pm_id']) {
  const port = process.env['PORT'] || 4280;
  app.listen(port, (error) => {
    if (error) {
      throw error;
    }

    console.log(`Node Express server listening on http://localhost:${port}`);
  });
}

/**
 * Request handler used by the Angular CLI (for dev-server and during build) or Firebase Cloud Functions.
 */
export const reqHandler = createNodeRequestHandler(app);
