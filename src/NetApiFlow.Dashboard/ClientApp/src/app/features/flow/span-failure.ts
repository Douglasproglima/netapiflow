import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';

export type SpanFailure = 'gone' | 'unavailable';

export function spanFailureOf(error: unknown): SpanFailure {
  return error instanceof HttpErrorResponse && error.status === HttpStatusCode.NotFound
    ? 'gone'
    : 'unavailable';
}

export interface FailedSpanLookup {
  readonly nodeId: string;
  readonly failure: SpanFailure;
}
