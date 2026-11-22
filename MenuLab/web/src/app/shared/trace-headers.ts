import { InjectionToken } from '@angular/core';

/** Server-only: W3C trace context of the request being rendered, added to SSR calls to the API. */
export const SERVER_TRACE_HEADERS = new InjectionToken<() => Record<string, string>>('SERVER_TRACE_HEADERS');
