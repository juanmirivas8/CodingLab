import { ErrorHandler, Injectable, PLATFORM_ID, inject } from '@angular/core';
import { DOCUMENT, isPlatformBrowser } from '@angular/common';
import type { BrowserTelemetry } from './browser-telemetry';

/**
 * Facade over the browser telemetry SDK. The SDK chunk is imported only in the browser and only after first render, so
 * guest pages opened from a QR code keep a small critical path. Errors raised before it loads are queued.
 */
@Injectable({ providedIn: 'root' })
export class Telemetry {
  private readonly document = inject(DOCUMENT);
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));
  private sdk: BrowserTelemetry | null = null;
  private pendingErrors: unknown[] = [];

  async start(): Promise<void> {
    if (!this.isBrowser || this.sdk) return;
    try {
      const { startBrowserTelemetry } = await import('./browser-telemetry');
      this.sdk = startBrowserTelemetry(this.document);
      this.pendingErrors.forEach((e) => this.sdk!.reportError(e));
      this.pendingErrors = [];
    } catch {
      // Telemetry must never affect the page.
    }
  }

  reportError(error: unknown): void {
    if (!this.isBrowser) return;
    if (this.sdk) this.sdk.reportError(error);
    else if (this.pendingErrors.length < 20) this.pendingErrors.push(error);
  }

  startNavigation(url: string): () => void {
    return this.sdk?.startNavigation(url) ?? (() => undefined);
  }
}

/** Angular's error handler, also reporting the error (without personal data) to telemetry. */
@Injectable()
export class TelemetryErrorHandler extends ErrorHandler {
  private readonly telemetry = inject(Telemetry);

  override handleError(error: unknown): void {
    super.handleError(error);
    this.telemetry.reportError(error);
  }
}
