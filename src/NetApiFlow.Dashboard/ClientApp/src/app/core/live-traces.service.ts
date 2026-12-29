import { Injectable, inject } from '@angular/core';
import {
  Observable,
  Subject,
  auditTime,
  catchError,
  defer,
  filter,
  finalize,
  merge,
  of,
  share,
  switchMap,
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

  private readonly traces$: Observable<FlowTraceSummary[] | null> = merge(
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
    share(),
  );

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
