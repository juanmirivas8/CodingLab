import { HttpErrorResponse } from '@angular/common/http';

/** An RFC 7807 problem returned by the API, with per-field validation messages. */
export interface Problem {
  status: number;
  title: string;
  code?: string;
  fieldErrors: Record<string, string[]>;
}

export function toProblem(error: unknown): Problem {
  if (error instanceof HttpErrorResponse) {
    const body = (error.error ?? {}) as { title?: string; detail?: string; code?: string; errors?: Record<string, string[]> };
    return {
      status: error.status,
      title: body.title ?? body.detail ?? 'Something went wrong. Please try again.',
      code: body.code,
      fieldErrors: body.errors ?? {},
    };
  }
  return { status: 0, title: 'Something went wrong. Please try again.', fieldErrors: {} };
}
