import { ApplicationConfig, ErrorHandler, PLATFORM_ID, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { provideClientHydration, withEventReplay } from '@angular/platform-browser';
import { HttpClient, provideHttpClient, withFetch, withInterceptors, withXsrfConfiguration } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { routes } from './app.routes';
import { serverApiInterceptor } from './shared/server-api.interceptor';
import { TelemetryErrorHandler } from './telemetry/telemetry';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(), // unhandled errors and rejections reach the ErrorHandler
    { provide: ErrorHandler, useClass: TelemetryErrorHandler },
    provideRouter(routes, withComponentInputBinding()),
    provideClientHydration(withEventReplay()),
    provideHttpClient(
      withFetch(),
      withInterceptors([serverApiInterceptor]),
      withXsrfConfiguration({ cookieName: 'XSRF-TOKEN', headerName: 'X-XSRF-TOKEN' }),
    ),
    // In the browser, get the antiforgery cookie before the first unsafe request.
    provideAppInitializer(() => {
      if (isPlatformBrowser(inject(PLATFORM_ID))) {
        return firstValueFrom(inject(HttpClient).get('/api/antiforgery')).catch(() => undefined);
      }
      return undefined;
    }),
  ],
};
