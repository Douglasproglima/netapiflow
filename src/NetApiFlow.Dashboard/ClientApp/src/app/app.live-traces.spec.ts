import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import {
  HttpTestingController,
  provideHttpClientTesting,
  TestRequest,
} from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { BreakpointObserver } from '@angular/cdk/layout';
import { BehaviorSubject, Subject } from 'rxjs';
import { App } from './app';
import { routes } from './app.routes';
import { SSE_REFRESH_AUDIT_MS, SseService } from './core/sse.service';
import { ThemeService } from './core/theme.service';
import { FlowEvent } from './core/models';

const LIVE_TRACES = 'api/traces/live';

describe('the in-progress count of the topbar and the live list of the Flow page', () => {
  let httpMock: HttpTestingController;
  let liveRequests: number;
  const events = new Subject<FlowEvent>();

  function answer(request: TestRequest): void {
    const url = request.request.url;
    if (url === LIVE_TRACES) {
      liveRequests++;
      request.flush([]);
    } else if (url === 'api/config') {
      request.flush({
        slowThresholdMicros: 250_000,
        version: '0.1.0',
        openApiDocumentPath: '/openapi/v1.json',
        hostPathBase: '',
      });
    } else if (url === 'api/metrics') {
      request.flush({
        totalTraces: 0,
        errorCount: 0,
        errorRate: 0,
        averageDurationMicros: 0,
        p95DurationMicros: 0,
        maxDurationMicros: 0,
      });
    } else if (url === 'api/traces') {
      request.flush({ totalCount: 0, items: [] });
    } else if (url.endsWith('.json')) {
      request.flush({ paths: {} });
    } else {
      request.flush([]);
    }
  }

  async function answerEverything(): Promise<void> {
    for (let round = 0; round < 5; round++) {
      for (const request of httpMock.match(() => true)) {
        answer(request);
      }
      await TestBed.inject(Router).navigated;
      await Promise.resolve();
    }
  }

  async function openTheFlowPage() {
    localStorage.clear();
    liveRequests = 0;
    TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter(routes),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: BreakpointObserver,
          useValue: { observe: () => new BehaviorSubject({ matches: false, breakpoints: {} }) },
        },
        {
          provide: SseService,
          useValue: {
            state: signal<'connecting' | 'open' | 'closed'>('open'),
            events$: events.asObservable(),
            reconnected$: new Subject<void>().asObservable(),
            connect: vi.fn(),
            disconnect: vi.fn(),
          },
        },
        { provide: ThemeService, useValue: { isDark: signal(true), toggle: vi.fn() } },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl('/');
    for (let round = 0; round < 5; round++) {
      await fixture.whenStable();
      await answerEverything();
    }
    await fixture.whenStable();
    return fixture;
  }

  it('share one GET /traces/live for each trace event', async () => {
    const fixture = await openTheFlowPage();
    expect(fixture.nativeElement.querySelector('app-flow-page')).not.toBeNull();
    liveRequests = 0;

    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval'] });
    events.next({
      eventId: 1,
      type: 'TraceCompleted',
      traceId: 't1',
      timestamp: '2026-01-01T00:00:00Z',
    });
    vi.advanceTimersByTime(SSE_REFRESH_AUDIT_MS + 10);
    vi.useRealTimers();
    await answerEverything();

    expect(liveRequests).toBe(1);
  });
});
