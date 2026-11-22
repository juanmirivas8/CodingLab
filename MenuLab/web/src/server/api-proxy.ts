import type { Request, RequestHandler } from 'express';
import { request as httpRequest } from 'node:http';
import { request as httpsRequest } from 'node:https';
import { traceHeaders } from './telemetry';

/** Base URL of the MenuLab API; one environment variable for host and container runs (D10). */
export const apiBaseUrl = (): string => process.env['MENULAB_API_URL'] ?? 'http://localhost:5280';

/**
 * Minimal same-origin reverse proxy for `/api/**` to the .NET API. Streams bodies both ways and
 * forwards cookies and headers unchanged, so the browser only ever talks to the web origin.
 */
export function createApiProxy(extraHeaders: (req: Request) => Record<string, string> = () => ({})): RequestHandler {
  return (req, res) => {
    const target = new URL(req.originalUrl, apiBaseUrl());
    const send = target.protocol === 'https:' ? httpsRequest : httpRequest;
    const upstream = send(
      target,
      {
        method: req.method,
        headers: {
          ...req.headers,
          ...extraHeaders(req),
          ...traceHeaders(), // the API request joins this request's trace
          host: target.host,
          'x-forwarded-host': req.headers.host ?? '',
          'x-forwarded-proto': req.protocol,
        },
      },
      (upstreamRes) => {
        res.writeHead(upstreamRes.statusCode ?? 502, upstreamRes.headers);
        upstreamRes.pipe(res);
      },
    );
    upstream.on('error', () => {
      if (!res.headersSent) {
        res.status(502).json({ title: 'API unavailable' });
      } else {
        res.end();
      }
    });
    req.pipe(upstream);
  };
}
