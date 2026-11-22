import { ROOT_CONTEXT, context, propagation, trace, type Context, type ContextManager, type Span } from '@opentelemetry/api';
import { W3CTraceContextPropagator } from '@opentelemetry/core';
import { BatchSpanProcessor, TracerProvider, type ReadableSpan, type SpanProcessor } from '@opentelemetry/sdk-trace';
import { BatchLogRecordProcessor, LoggerProvider } from '@opentelemetry/sdk-logs';
import { OTLPTraceExporter } from '@opentelemetry/exporter-trace-otlp-http';
import { OTLPLogExporter } from '@opentelemetry/exporter-logs-otlp-http';
import { resourceFromAttributes } from '@opentelemetry/resources';
import { registerInstrumentations } from '@opentelemetry/instrumentation';
import { DocumentLoadInstrumentation } from '@opentelemetry/instrumentation-document-load';
import { FetchInstrumentation } from '@opentelemetry/instrumentation-fetch';
import { describeError, isTracedRequest, pageContext, serverTraceparent } from './telemetry-rules';
import { isDeniedKey, scrubValue } from '../../server/scrub';

/**
 * Browser telemetry (D12), loaded lazily after the first render: document load, same-origin /api fetches, client-side
 * navigations and unhandled errors, exported in batches to the same-origin relay /otlp/v1/{traces,logs}.
 */
export interface BrowserTelemetry {
  reportError(error: unknown): void;
  startNavigation(url: string): () => void;
}

/**
 * Minimal context manager for zoneless Angular: a synchronous stack whose base is the server page's trace context, so
 * fetches started outside any span still join the trace of the server-rendered page.
 */
class PageContextManager implements ContextManager {
  private stack: Context[] = [];
  constructor(private readonly base: Context) {}
  active(): Context { return this.stack.at(-1) ?? this.base; }
  with<A extends unknown[], F extends (...args: A) => ReturnType<F>>(ctx: Context, fn: F, thisArg?: ThisParameterType<F>, ...args: A): ReturnType<F> {
    this.stack.push(ctx);
    try { return fn.call(thisArg, ...args); } finally { this.stack.pop(); }
  }
  bind<T>(ctx: Context, target: T): T {
    if (typeof target !== 'function') return target;
    const run = (fn: (...a: unknown[]) => unknown) => (...a: unknown[]) => this.with(ctx, () => fn(...a));
    return run(target as (...a: unknown[]) => unknown) as T;
  }
  enable(): this { return this; }
  disable(): this { this.stack = []; return this; }
}

/** Applies the deny list in the browser (user agent, query strings, email-like values) before spans are batched for export. */
class ScrubSpanProcessor implements SpanProcessor {
  onStart(): void {}
  onEnd(span: ReadableSpan): void {
    const attributes = span.attributes as Record<string, unknown>;
    for (const key of Object.keys(attributes)) {
      if (isDeniedKey(key)) delete attributes[key];
      else attributes[key] = scrubValue(key, attributes[key]);
    }
  }
  forceFlush(): Promise<void> { return Promise.resolve(); }
  shutdown(): Promise<void> { return Promise.resolve(); }
}

export function startBrowserTelemetry(doc: Document): BrowserTelemetry {
  const resource = resourceFromAttributes({ 'service.name': 'menulab-browser' });
  const propagator = new W3CTraceContextPropagator();
  const traceparent = serverTraceparent(doc);
  const base = traceparent ? propagator.extract(ROOT_CONTEXT, { traceparent }, { get: (c, k) => (c as Record<string, string>)[k], keys: (c) => Object.keys(c as object) }) : ROOT_CONTEXT;

  const tracerProvider = new TracerProvider({
    resource,
    spanProcessors: [new ScrubSpanProcessor(), new BatchSpanProcessor({ exporter: new OTLPTraceExporter({ url: '/otlp/v1/traces' }), scheduledDelayMillis: 2000, maxQueueSize: 512 })],
  });
  context.setGlobalContextManager(new PageContextManager(base));
  propagation.setGlobalPropagator(propagator);
  trace.setGlobalTracerProvider(tracerProvider);

  const origin = doc.location.origin;
  registerInstrumentations({
    tracerProvider,
    instrumentations: [
      new DocumentLoadInstrumentation(),
      new FetchInstrumentation({
        ignoreUrls: [{ test: (url: string) => !isTracedRequest(url, origin) } as unknown as RegExp],
        propagateTraceHeaderCorsUrls: [], // never send traceparent to other origins
        clearTimingResources: true,
      }),
    ],
  });

  const loggerProvider = new LoggerProvider({
    resource,
    processors: [new BatchLogRecordProcessor({ exporter: new OTLPLogExporter({ url: '/otlp/v1/logs' }), scheduledDelayMillis: 2000 })],
  });
  const logger = loggerProvider.getLogger('menulab-browser');
  const tracer = trace.getTracer('menulab-browser');

  return {
    reportError(error: unknown): void {
      const attributes = describeError(error, doc.location);
      logger.emit({ severityNumber: 17, severityText: 'ERROR', body: attributes['exception.message'], attributes, context: context.active() });
    },
    startNavigation(url: string): () => void {
      const path = url.split(/[?#]/)[0];
      const span: Span = tracer.startSpan(`navigation ${path}`, { attributes: { 'url.path': path, ...pageContext(path) } });
      return () => span.end();
    },
  };
}
