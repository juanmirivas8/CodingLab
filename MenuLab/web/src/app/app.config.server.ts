import { mergeApplicationConfig, ApplicationConfig } from '@angular/core';
import { provideServerRendering, withRoutes } from '@angular/ssr';
import { context, propagation } from '@opentelemetry/api';
import { appConfig } from './app.config';
import { serverRoutes } from './app.routes.server';
import { SERVER_TRACE_HEADERS } from './shared/trace-headers';

const serverConfig: ApplicationConfig = {
  providers: [
    provideServerRendering(withRoutes(serverRoutes)),
    // SSR calls to the API join the trace of the page request being rendered.
    {
      provide: SERVER_TRACE_HEADERS,
      useValue: () => {
        const carrier: Record<string, string> = {};
        propagation.inject(context.active(), carrier);
        return carrier;
      },
    },
  ],
};

export const config = mergeApplicationConfig(appConfig, serverConfig);
