import express, { type Request, type RequestHandler, type Response } from 'express';

/** Largest browser telemetry batch accepted by the relay. */
export const OTLP_RELAY_LIMIT_BYTES = 256 * 1024;
const SIGNALS = new Set(['traces', 'metrics', 'logs']);

export interface RelayRequest {
  signal: string;
  origin: string | undefined;
  /** The web app's own origin (MENULAB_PUBLIC_ORIGIN, or derived from the request). */
  allowedOrigin: string;
  body: Uint8Array;
  contentType: string;
}

export type RelayDecision = { status: 202 } | { status: 400 | 403 | 404 | 413; reason: string };

/** Pure decision: only same-origin browser telemetry of a known signal within the size limit is forwarded. */
export function decide(request: RelayRequest): RelayDecision {
  if (!SIGNALS.has(request.signal)) return { status: 404, reason: 'unknown signal' };
  if (!request.origin || request.origin !== request.allowedOrigin) return { status: 403, reason: 'cross-origin' };
  if (request.body.byteLength > OTLP_RELAY_LIMIT_BYTES) return { status: 413, reason: 'too large' };
  if (request.body.byteLength === 0) return { status: 400, reason: 'empty' };
  return { status: 202 };
}

export type Forward = (url: string, body: Uint8Array, contentType: string) => Promise<unknown>;

/** Default forwarder: fire-and-forget with a short timeout; failures only drop telemetry. */
export const fetchForward: Forward = (url, body, contentType) =>
  fetch(url, { method: 'POST', body: Buffer.from(body), headers: { 'content-type': contentType }, signal: AbortSignal.timeout(2000) });

/**
 * POST /otlp/v1/{traces|metrics|logs}: accepts browser telemetry from the platform's own pages only, within the size
 * limit, and forwards it as-is to the collector (MENULAB_OTLP_RELAY_TARGET). The response never waits for the collector.
 */
export function createOtlpRelay(target: string | undefined, publicOrigin: string | undefined, forward: Forward = fetchForward): RequestHandler[] {
  const raw = express.raw({ type: () => true, limit: OTLP_RELAY_LIMIT_BYTES });
  const handler: RequestHandler = (req: Request, res: Response) => {
    const decision = decide({
      signal: String(req.params['signal']),
      origin: req.headers.origin,
      allowedOrigin: publicOrigin ?? `${req.protocol}://${req.headers.host}`,
      body: Buffer.isBuffer(req.body) ? req.body : new Uint8Array(),
      contentType: req.headers['content-type'] ?? 'application/json',
    });
    if (decision.status !== 202) {
      res.status(decision.status).end();
      return;
    }
    res.status(202).end();
    if (target) {
      void forward(`${target}/v1/${req.params['signal']}`, req.body as Buffer, req.headers['content-type'] ?? 'application/json').catch(() => undefined);
    }
  };
  // express.raw rejects bodies over the limit with 413 before the handler runs; answer without detail.
  const tooLarge = (error: { type?: string; status?: number }, _req: Request, res: Response, next: (e?: unknown) => void) =>
    error?.type === 'entity.too.large' ? res.status(413).end() : next(error);
  return [raw, handler, tooLarge as unknown as RequestHandler];
}
