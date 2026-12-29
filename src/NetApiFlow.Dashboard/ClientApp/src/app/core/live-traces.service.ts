import { Injectable, inject } from '@angular/core';
import { Observable, auditTime, catchError, filter, merge, of, shareReplay, switchMap } from 'rxjs';
import { ApiService } from './api.service';
import { FlowTraceSummary } from './models';
import { SSE_REFRESH_AUDIT_MS, SseService } from './sse.service';

@Injectable({ providedIn: 'root' })
export class LiveTracesService {
  private readonly api = inject(ApiService);
  private readonly sse = inject(SseService);

  readonly traces$: Observable<FlowTraceSummary[] | null> = merge(
    of(undefined),
    this.sse.events$.pipe(
      filter((event) => event.type === 'TraceStarted' || event.type === 'TraceCompleted'),
      auditTime(SSE_REFRESH_AUDIT_MS),
    ),
  ).pipe(
    switchMap(() => this.api.getLiveTraces().pipe(catchError(() => of(null)))),
    shareReplay({ bufferSize: 1, refCount: true }),
  );
}
