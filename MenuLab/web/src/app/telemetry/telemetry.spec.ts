import { TestBed } from '@angular/core/testing';
import { ErrorHandler, PLATFORM_ID } from '@angular/core';
import { describeError, isTracedRequest, pageContext, serverTraceparent } from './telemetry-rules';
import { Telemetry, TelemetryErrorHandler } from './telemetry';

describe('browser telemetry rules', () => {
  const origin = 'http://localhost:4280';

  it('traces (and propagates traceparent to) same-origin /api calls only', () => {
    expect(isTracedRequest('/api/guest/roma', origin)).toBe(true);
    expect(isTracedRequest('http://localhost:4280/api/auth/staff/me', origin)).toBe(true);
    expect(isTracedRequest('/otlp/v1/traces', origin)).toBe(false);
    expect(isTracedRequest('/main.js', origin)).toBe(false);
    expect(isTracedRequest('https://accounts.google.com/api/x', origin)).toBe(false);
  });

  it('derives audience and Location from the page path', () => {
    expect(pageContext('/v/roma-centro/t/12')).toEqual({ 'menulab.audience': 'guest', 'menulab.location.slug': 'roma-centro' });
    expect(pageContext('/admin/orgs/1')).toEqual({ 'menulab.audience': 'staff' });
    expect(pageContext('/')).toEqual({ 'menulab.audience': 'anonymous' });
  });

  it('describes errors with page and audience but without personal data', () => {
    const attributes = describeError(new TypeError('No guest found for ana@example.test'), { pathname: '/v/roma-centro' });
    expect(attributes['exception.type']).toBe('TypeError');
    expect(attributes['exception.message']).toBe('No guest found for [redacted]');
    expect(attributes['url.path']).toBe('/v/roma-centro');
    expect(attributes['menulab.location.slug']).toBe('roma-centro');
    expect(JSON.stringify(attributes)).not.toContain('ana@example.test');
  });

  it('reads the server trace context from the page', () => {
    const doc = document.implementation.createHTMLDocument();
    doc.head.innerHTML = '<meta name="traceparent" content="00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01">';
    expect(serverTraceparent(doc)).toBe('00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01');
  });
});

describe('TelemetryErrorHandler', () => {
  it('reports unhandled errors to telemetry, queueing them until the SDK has loaded', () => {
    TestBed.configureTestingModule({ providers: [{ provide: ErrorHandler, useClass: TelemetryErrorHandler }, { provide: PLATFORM_ID, useValue: 'browser' }] });
    const telemetry = TestBed.inject(Telemetry);
    const report = vi.spyOn(telemetry, 'reportError');
    vi.spyOn(console, 'error').mockImplementation(() => undefined);

    TestBed.inject(ErrorHandler).handleError(new Error('boom'));

    expect(report).toHaveBeenCalledWith(new Error('boom'));
    expect(telemetry['pendingErrors']).toHaveLength(1);
  });

  it('does nothing during server rendering', () => {
    TestBed.configureTestingModule({ providers: [{ provide: PLATFORM_ID, useValue: 'server' }] });
    const telemetry = TestBed.inject(Telemetry);
    telemetry.reportError(new Error('boom'));
    expect(telemetry['pendingErrors']).toHaveLength(0);
  });
});
