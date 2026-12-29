import { Injectable, inject } from '@angular/core';
import {
  Observable,
  Subject,
  auditTime,
  catchError,
  defer,
  filter,
  finalize,
  map,
  merge,
  of,
  share,
  switchMap,
  tap,
} from 'rxjs';
import { ApiService } from './api.service';
import { FlowTraceSummary } from './models';
import { SSE_REFRESH_AUDIT_MS, SseService } from './sse.service';

@Injectable({ providedIn: 'root' })
export class LiveTracesService {
  private readonly api = inject(ApiService);
  private readonly sse = inject(SseService);
  private readonly refreshRequests = new Subject<void>();
  private requestInFlight = false;

  private readonly discardedSinceTheLastAnswer = new Set<string>();
  private shown: FlowTraceSummary[] | null = null;

  private readonly answers$: Observable<FlowTraceSummary[] | null> = merge(
    this.refreshRequests,
    this.sse.reconnected$,
    this.sse.events$.pipe(
      filter((event) => event.type === 'TraceStarted' || event.type === 'TraceCompleted'),
      auditTime(SSE_REFRESH_AUDIT_MS),
    ),
  ).pipe(
    switchMap(() =>
      defer(() => {
        this.requestInFlight = true;
        return this.api.getLiveTraces().pipe(
          catchError(() => of(null)),
          finalize(() => (this.requestInFlight = false)),
        );
      }),
    ),
    map((answer) => {
      const kept = this.withoutTheDiscarded(answer);
      this.discardedSinceTheLastAnswer.clear();
      return kept;
    }),
  );

  private readonly discards$: Observable<FlowTraceSummary[] | null> = this.sse.events$.pipe(
    filter((event) => event.type === 'TraceDiscarded'),
    tap((event) => this.discardedSinceTheLastAnswer.add(event.traceId)),
    filter((event) => this.shown?.some((trace) => trace.traceId === event.traceId) === true),
    map(() => this.withoutTheDiscarded(this.shown)),
  );

  private readonly traces$: Observable<FlowTraceSummary[] | null> = merge(
    this.answers$,
    this.discards$,
  ).pipe(
    tap((traces) => (this.shown = traces)),
    share(),
  );

  private withoutTheDiscarded(traces: FlowTraceSummary[] | null): FlowTraceSummary[] | null {
    return traces && traces.filter((trace) => !this.discardedSinceTheLastAnswer.has(trace.traceId));
  }

  watch(): Observable<FlowTraceSummary[] | null> {
    return new Observable<FlowTraceSummary[] | null>((subscriber) => {
      const subscription = this.traces$.subscribe(subscriber);
      if (!this.requestInFlight) {
        this.refreshRequests.next();
      }
      return subscription;
    });
  }
}
