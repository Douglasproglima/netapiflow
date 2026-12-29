import { TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { InsightsComponent } from './insights.component';
import { DashboardConfig, EndpointDescriptor, RouteStat } from '../../core/models';
import { formatStartedAtShort } from '../../shared/started-at-format';

const CONFIG: DashboardConfig = {
  slowThresholdMicros: 250_000,
  version: '0.1.0',
  tailSamplingEnabled: false,
  successSampleRate: 0.1,
  openApiDocumentPath: '/openapi/v1.json',
  hostPathBase: '',
};

const ROUTE_STATS: RouteStat[] = [
  {
    method: 'GET',
    routeTemplate: '/api/orders/{id}',
    executionCount: 612,
    errorCount: 9,
    medianDurationMicros: 18_200,
    averageDurationMicros: 21_500,
    p95DurationMicros: 88_200,
    maxDurationMicros: 412_000,
  },
  {
    method: 'POST',
    routeTemplate: '/api/orders',
    executionCount: 40,
    errorCount: 0,
    medianDurationMicros: 5_000,
    averageDurationMicros: 5_500,
    p95DurationMicros: 9_000,
    maxDurationMicros: 12_000,
  },
];

const ENDPOINTS: EndpointDescriptor[] = [
  { method: 'GET', routeTemplate: '/api/orders/{id}', displayName: 'GET /api/orders/{id}' },
  { method: 'POST', routeTemplate: '/api/orders', displayName: 'POST /api/orders' },
  { method: 'DELETE', routeTemplate: '/api/orders/{id}', displayName: 'DELETE /api/orders/{id}' },
];

const HOUR_MS = 60 * 60 * 1000;

function flushOldestStored(httpMock: HttpTestingController, oldestStartedAt: string | null): void {
  httpMock
    .expectOne(
      (req) =>
        req.url === 'api/traces' &&
        req.params.get('sort') === 'startedAt' &&
        req.params.get('order') === 'asc' &&
        req.params.get('pageSize') === '1',
    )
    .flush({
      totalCount: oldestStartedAt ? 1 : 0,
      items: oldestStartedAt ? [{ traceId: 'oldest', startedAt: oldestStartedAt }] : [],
    });
}

function flushInitial(
  httpMock: HttpTestingController,
  stats: RouteStat[],
  endpoints: EndpointDescriptor[],
  config: DashboardConfig = CONFIG,
  oldestStartedAt: string | null = new Date(Date.now() - 7 * 24 * HOUR_MS + 60_000).toISOString(),
): void {
  httpMock.expectOne((req) => req.url === 'api/metrics/routes').flush(stats);
  httpMock.expectOne((req) => req.url === 'api/endpoints').flush(endpoints);
  flushOldestStored(httpMock, oldestStartedAt);
  httpMock.expectOne((req) => req.url === 'api/config').flush(config);
}

describe('InsightsComponent', () => {
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('shows the tail-sampling banner when the backend reports it enabled', async () => {
    const fixture = TestBed.createComponent(InsightsComponent);
    await fixture.whenStable();
    flushInitial(httpMock, ROUTE_STATS, ENDPOINTS, {
      ...CONFIG,
      tailSamplingEnabled: true,
      successSampleRate: 0.1,
    });
    await fixture.whenStable();

    const banner = fixture.nativeElement.querySelector('.insights__tail-sampling-banner');
    expect(banner).not.toBeNull();
    expect(banner!.textContent).toContain('10%');
  });

  it('hides the tail-sampling banner when the backend reports it disabled', async () => {
    const fixture = TestBed.createComponent(InsightsComponent);
    await fixture.whenStable();
    flushInitial(httpMock, ROUTE_STATS, ENDPOINTS, { ...CONFIG, tailSamplingEnabled: false });
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('.insights__tail-sampling-banner')).toBeNull();
  });

  it('shows the slowest routes ordered by p95 duration descending', async () => {
    const fixture = TestBed.createComponent(InsightsComponent);
    await fixture.whenStable();
    flushInitial(httpMock, ROUTE_STATS, ENDPOINTS);
    await fixture.whenStable();

    const rows = fixture.nativeElement
      .querySelectorAll('.insights__block')[0]
      .querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].querySelectorAll('td')[1].textContent?.trim()).toBe('/api/orders/{id}');
  });

  it('shows only routes with errors in the top errors block', async () => {
    const fixture = TestBed.createComponent(InsightsComponent);
    await fixture.whenStable();
    flushInitial(httpMock, ROUTE_STATS, ENDPOINTS);
    await fixture.whenStable();

    const rows = fixture.nativeElement
      .querySelectorAll('.insights__block')[1]
      .querySelectorAll('tbody tr');
    expect(rows.length).toBe(1);
    expect(rows[0].querySelectorAll('td')[1].textContent?.trim()).toBe('/api/orders/{id}');
  });

  it('lists dead routes: endpoints with no matching route stat in the window', async () => {
    const fixture = TestBed.createComponent(InsightsComponent);
    await fixture.whenStable();
    flushInitial(httpMock, ROUTE_STATS, ENDPOINTS);
    await fixture.whenStable();

    const rows = fixture.nativeElement
      .querySelectorAll('.insights__block')[2]
      .querySelectorAll('tbody tr');
    expect(rows.length).toBe(1);
    expect(rows[0].querySelectorAll('td')[0].textContent?.trim()).toBe('DELETE');
    expect(rows[0].querySelectorAll('td')[1].textContent?.trim()).toBe('/api/orders/{id}');
  });

  it('adds a tail-sampling caveat next to dead routes when tail sampling is enabled (M10)', async () => {
    const fixture = TestBed.createComponent(InsightsComponent);
    await fixture.whenStable();
    flushInitial(httpMock, ROUTE_STATS, ENDPOINTS, {
      ...CONFIG,
      tailSamplingEnabled: true,
      successSampleRate: 0.1,
    });
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).toContain('A amostragem baseada em cauda está ativa');
  });

  it('shows no tail-sampling caveat next to dead routes when tail sampling is disabled', async () => {
    const fixture = TestBed.createComponent(InsightsComponent);
    await fixture.whenStable();
    flushInitial(httpMock, ROUTE_STATS, ENDPOINTS, { ...CONFIG, tailSamplingEnabled: false });
    await fixture.whenStable();

    expect(fixture.nativeElement.textContent).not.toContain(
      'A amostragem baseada em cauda está ativa',
    );
  });

  it('shows an explicit empty state for dead routes when every route ran', async () => {
    const fixture = TestBed.createComponent(InsightsComponent);
    await fixture.whenStable();
    flushInitial(httpMock, ROUTE_STATS, ENDPOINTS.slice(0, 2));
    await fixture.whenStable();

    // pt-BR is the default language.
    expect(fixture.nativeElement.textContent).toContain(
      'Toda rota rastreável foi executada nesta janela.',
    );
  });

  it('shows an explicit error state when the request fails', async () => {
    const fixture = TestBed.createComponent(InsightsComponent);
    await fixture.whenStable();
    httpMock.expectOne((req) => req.url === 'api/endpoints');
    httpMock.expectOne((req) => req.url === 'api/traces');
    httpMock.expectOne((req) => req.url === 'api/config');
    httpMock
      .expectOne((req) => req.url === 'api/metrics/routes')
      .flush('boom', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    // pt-BR is the default language.
    expect(fixture.nativeElement.textContent).toContain('Falha ao carregar os insights.');
  });

  it('refetches both routes and endpoints with the expected from when the window changes', async () => {
    const fixture = TestBed.createComponent(InsightsComponent);
    await fixture.whenStable();
    flushInitial(httpMock, ROUTE_STATS, ENDPOINTS);
    await fixture.whenStable();

    fixture.componentInstance.selectWindow('24h');
    await fixture.whenStable();

    const routesReq = httpMock.expectOne((req) => req.url === 'api/metrics/routes');
    const from = new Date(routesReq.request.params.get('from') as string);
    const hoursAgo = (Date.now() - from.getTime()) / (60 * 60 * 1000);
    expect(hoursAgo).toBeGreaterThan(23);
    expect(hoursAgo).toBeLessThan(25);
    routesReq.flush([]);
    httpMock.expectOne((req) => req.url === 'api/endpoints').flush([]);
    flushOldestStored(httpMock, null);
  });

  it('always reflects the latest window, never a stale response that arrives after a newer one (M4)', async () => {
    const fixture = TestBed.createComponent(InsightsComponent);
    await fixture.whenStable();
    flushInitial(httpMock, ROUTE_STATS, ENDPOINTS);
    await fixture.whenStable();

    fixture.componentInstance.selectWindow('24h');
    await fixture.whenStable();
    const firstRoutesReq = httpMock.expectOne((req) => req.url === 'api/metrics/routes');
    const firstEndpointsReq = httpMock.expectOne((req) => req.url === 'api/endpoints');
    const firstOldestReq = httpMock.expectOne((req) => req.url === 'api/traces');

    fixture.componentInstance.selectWindow('30d');
    await fixture.whenStable();

    // `switchMap` (M4) unsubscribes the first (now stale) window's pair the moment the second
    // window's request starts.
    expect(firstRoutesReq.cancelled).toBe(true);
    expect(firstEndpointsReq.cancelled).toBe(true);
    expect(firstOldestReq.cancelled).toBe(true);

    const secondRoutesReq = httpMock.expectOne((req) => req.url === 'api/metrics/routes');
    const secondEndpointsReq = httpMock.expectOne((req) => req.url === 'api/endpoints');
    secondRoutesReq.flush([ROUTE_STATS[0]]);
    secondEndpointsReq.flush(ENDPOINTS);
    flushOldestStored(httpMock, null);
    await fixture.whenStable();

    expect(fixture.componentInstance.routeStats()).toEqual([ROUTE_STATS[0]]);
  });

  describe('the part of the window the stored executions cover', () => {
    it('says from when the numbers count, and the dead routes too, when the oldest stored execution is well after the start of the window', async () => {
      const oldest = new Date(Date.now() - 20 * HOUR_MS).toISOString();
      const fixture = TestBed.createComponent(InsightsComponent);
      await fixture.whenStable();
      flushInitial(httpMock, ROUTE_STATS, ENDPOINTS, CONFIG, oldest);
      await fixture.whenStable();

      const since = formatStartedAtShort(new Date(oldest));
      const page = fixture.nativeElement as HTMLElement;
      expect(page.querySelector('.insights__coverage')?.textContent?.trim()).toBe(
        `Os números só cobrem as execuções desde ${since}, a mais antiga guardada nesta janela.`,
      );
      expect(page.textContent).toContain(`Sem execução desde ${since}.`);
    });

    it('says the same when every route ran', async () => {
      const oldest = new Date(Date.now() - 20 * HOUR_MS).toISOString();
      const fixture = TestBed.createComponent(InsightsComponent);
      await fixture.whenStable();
      flushInitial(httpMock, ROUTE_STATS, ENDPOINTS.slice(0, 2), CONFIG, oldest);
      await fixture.whenStable();

      expect(fixture.nativeElement.textContent).toContain(
        `Toda rota rastreável foi executada desde ${formatStartedAtShort(new Date(oldest))}.`,
      );
    });

    it('says nothing about it when the stored executions reach the start of the window', async () => {
      const fixture = TestBed.createComponent(InsightsComponent);
      await fixture.whenStable();
      flushInitial(httpMock, ROUTE_STATS, ENDPOINTS);
      await fixture.whenStable();

      expect(fixture.nativeElement.querySelector('.insights__coverage')).toBeNull();
      expect(fixture.nativeElement.textContent).not.toContain('desde');
    });
  });
});
