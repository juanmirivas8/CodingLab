import { context, propagation, trace, SpanKind, SpanStatusCode, type Context } from '@opentelemetry/api';
import { NodeSDK } from '@opentelemetry/sdk-node';
import { BatchSpanProcessor, ParentBasedSampler, AlwaysOnSampler, type ReadableSpan, type SpanExporter } from '@opentelemetry/sdk-trace';
import { PeriodicExportingMetricReader } from '@opentelemetry/sdk-metrics';
import { BatchLogRecordProcessor, type LogRecordExporter, type ReadableLogRecord } from '@opentelemetry/sdk-logs';
import { OTLPTraceExporter } from '@opentelemetry/exporter-trace-otlp-http';
import { OTLPMetricExporter } from '@opentelemetry/exporter-metrics-otlp-http';
import { OTLPLogExporter } from '@opentelemetry/exporter-logs-otlp-http';
import { resourceFromAttributes } from '@opentelemetry/resources';
import type { ExportResult } from '@opentelemetry/core';
import type { NextFunction, Request, Response } from 'express';
import { scrubAttributes, scrubValue } from './scrub';

/**
 * OpenTelemetry for the SSR web server (D12), started before the Angular server bootstraps. Exports traces, metrics and
 * logs over OTLP/HTTP (JSON) to OTEL_EXPORTER_OTLP_ENDPOINT — the collector's OTLP *HTTP* endpoint, because the gRPC
 * exporter cannot be bundled into the ES-module server output. With no endpoint configured nothing is exported. Batching with short
 * timeouts means an unreachable collector only drops telemetry.
 *
 * The server bundle is an ES module, which Node auto-instrumentation cannot patch without a loader hook, so requests are
 * traced explicitly by {@link traceRequests} and W3C trace context is propagated by our own proxy and SSR API calls.
 */
const endpoint = process.env['OTEL_EXPORTER_OTLP_ENDPOINT'];
const serviceName = process.env['OTEL_SERVICE_NAME'] ?? 'menulab-web';

/** Applies the deny list to spans before they reach the real exporter. */
class ScrubbingSpanExporter implements SpanExporter {
  constructor(private readonly inner: SpanExporter) {}
  export(spans: ReadableSpan[], done: (result: ExportResult) => void): void {
    const scrubbed = spans.map((s) => Object.assign(Object.create(Object.getPrototypeOf(s)), s, { attributes: scrubAttributes(s.attributes), name: scrubValue('name', s.name) }));
    this.inner.export(scrubbed, done);
  }
  shutdown(): Promise<void> { return this.inner.shutdown(); }
  forceFlush(): Promise<void> { return this.inner.forceFlush?.() ?? Promise.resolve(); }
}

class ScrubbingLogExporter implements LogRecordExporter {
  constructor(private readonly inner: LogRecordExporter) {}
  export(records: ReadableLogRecord[], done: (result: ExportResult) => void): void {
    const scrubbed = records.map((r) => Object.assign(Object.create(Object.getPrototypeOf(r)), r, { attributes: scrubAttributes(r.attributes), body: scrubValue('body', r.body) }));
    this.inner.export(scrubbed, done);
  }
  shutdown(): Promise<void> { return this.inner.shutdown(); }
  forceFlush(): Promise<void> { return this.inner.forceFlush(); }
}

let sdk: NodeSDK | undefined;

export function startTelemetry(): void {
  if (!endpoint || sdk) return;
  const timeoutMillis = 2000;
  sdk = new NodeSDK({
    resource: resourceFromAttributes({ 'service.name': serviceName }),
    sampler: new ParentBasedSampler({ root: new AlwaysOnSampler() }),
    spanProcessors: [new BatchSpanProcessor({ exporter: new ScrubbingSpanExporter(new OTLPTraceExporter({ url: `${endpoint}/v1/traces`, timeoutMillis })), maxQueueSize: 2048, exportTimeoutMillis: timeoutMillis })],
    metricReaders: [new PeriodicExportingMetricReader({ exporter: new OTLPMetricExporter({ url: `${endpoint}/v1/metrics`, timeoutMillis }), exportIntervalMillis: 15000, exportTimeoutMillis: timeoutMillis })],
    logRecordProcessors: [new BatchLogRecordProcessor({ exporter: new ScrubbingLogExporter(new OTLPLogExporter({ url: `${endpoint}/v1/logs`, timeoutMillis })), exportTimeoutMillis: timeoutMillis })],
    instrumentations: [],
  });
  sdk.start();
  // Flush on shutdown, then exit: a SIGTERM listener replaces Node's default exit, so exit explicitly.
  for (const signal of ['SIGTERM', 'SIGINT'] as const) {
    process.once(signal, () => {
      const timeout = setTimeout(() => process.exit(0), timeoutMillis);
      void sdk?.shutdown().finally(() => { clearTimeout(timeout); process.exit(0); });
    });
  }
}

const tracer = trace.getTracer('menulab-web');

/** Paths kept out of traces (noise): static assets and the telemetry relay itself. */
function isNoise(path: string): boolean {
  return path.startsWith('/otlp/') || /\.(js|mjs|css|ico|png|svg|woff2?|map|txt)$/.test(path);
}

/**
 * Express middleware: one SERVER span per request (joining the caller's trace when a traceparent header arrives),
 * active for the whole request so SSR API calls and the /api proxy propagate it. Records path and status only — no
 * headers, cookies, query strings or client addresses.
 */
export function traceRequests(req: Request, res: Response, next: NextFunction): void {
  if (isNoise(req.path)) {
    next();
    return;
  }
  const parent = propagation.extract(context.active(), req.headers);
  const route = req.path.startsWith('/api/') ? '/api/*' : req.path.startsWith('/v/') ? '/v/:locationSlug' : req.path;
  const span = tracer.startSpan(`${req.method} ${route}`, {
    kind: SpanKind.SERVER,
    attributes: { 'http.request.method': req.method, 'url.path': req.path, 'http.route': route },
  }, parent);
  res.once('finish', () => {
    span.setAttribute('http.response.status_code', res.statusCode);
    if (res.statusCode >= 500) span.setStatus({ code: SpanStatusCode.ERROR });
    span.end();
  });
  context.with(trace.setSpan(parent, span), next);
}

/** W3C trace context headers for the current request, to forward to the API. */
export function traceHeaders(ctx: Context = context.active()): Record<string, string> {
  const carrier: Record<string, string> = {};
  propagation.inject(ctx, carrier);
  return carrier;
}

/** The current traceparent, injected into server-rendered HTML so the browser's page load joins the server trace. */
export function currentTraceparent(): string | undefined {
  return traceHeaders()['traceparent'];
}
