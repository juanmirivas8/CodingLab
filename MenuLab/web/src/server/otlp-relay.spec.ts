import { OTLP_RELAY_LIMIT_BYTES, decide } from './otlp-relay';
import { scrubAttributes } from './scrub';

describe('OTLP relay', () => {
  const base = { signal: 'traces', origin: 'http://localhost:4280', allowedOrigin: 'http://localhost:4280', body: new Uint8Array([1, 2, 3]), contentType: 'application/json' };

  it('accepts same-origin telemetry within the size limit', () => {
    expect(decide(base)).toEqual({ status: 202 });
    expect(decide({ ...base, signal: 'logs' })).toEqual({ status: 202 });
  });

  it('rejects payloads above the size limit without forwarding', () => {
    expect(decide({ ...base, body: new Uint8Array(OTLP_RELAY_LIMIT_BYTES + 1) }).status).toBe(413);
  });

  it('rejects cross-origin and origin-less requests', () => {
    expect(decide({ ...base, origin: 'https://evil.example' }).status).toBe(403);
    expect(decide({ ...base, origin: undefined }).status).toBe(403);
  });

  it('rejects unknown signals', () => {
    expect(decide({ ...base, signal: 'profiles' }).status).toBe(404);
  });
});

describe('deny list', () => {
  it('drops personal attributes and redacts emails and query strings', () => {
    const scrubbed = scrubAttributes({
      'client.address': '10.0.0.1',
      'user_agent.original': 'Firefox',
      'http.request.header.cookie': 'menulab.guest=abc',
      'url.full': 'http://localhost:4280/v/roma?email=a@b.example',
      'app.note': 'contact owner@example.test',
      'url.path': '/v/roma',
    });
    expect(scrubbed).toEqual({ 'url.full': 'http://localhost:4280/v/roma?[redacted]', 'app.note': 'contact [redacted]', 'url.path': '/v/roma' });
  });
});
