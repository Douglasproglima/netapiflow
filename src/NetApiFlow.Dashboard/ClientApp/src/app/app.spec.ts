import { ApplicationRef, Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, Routes } from '@angular/router';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { BreakpointObserver } from '@angular/cdk/layout';
import { BehaviorSubject, Subject } from 'rxjs';
import { LiveAnnouncer } from '@angular/cdk/a11y';
import { ANNOUNCEMENT_WINDOW_MS, App } from './app';
import { SSE_REFRESH_AUDIT_MS, SseService } from './core/sse.service';
import { FlowEvent } from './core/models';
import { StorageStatusService } from './core/storage-status.service';
import { ThemeService } from './core/theme.service';

@Component({ selector: 'app-stub', template: '' })
class StubPageComponent {}

// `data.title`/`data.subtitle` are translation keys (see app.routes.ts), not literal text.
const TEST_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'flow' },
  {
    path: 'flow',
    component: StubPageComponent,
    data: { title: 'nav.flow', subtitle: 'topbar.subtitle.flow' },
  },
  {
    path: 'history',
    component: StubPageComponent,
    data: { title: 'nav.history', subtitle: 'topbar.subtitle.history' },
  },
  { path: 'components', component: StubPageComponent, data: { title: 'nav.components' } },
  { path: 'runner', component: StubPageComponent, data: { title: 'nav.runner' } },
];

function fakeBreakpointObserver(initiallyNarrow: boolean) {
  const subject = new BehaviorSubject({ matches: initiallyNarrow, breakpoints: {} });
  return {
    fake: { observe: () => subject.asObservable() },
    emitNarrow: (matches: boolean) => subject.next({ matches, breakpoints: {} }),
  };
}

function fakeSseService() {
  const events = new Subject<FlowEvent>();
  return {
    state: signal<'connecting' | 'open' | 'closed'>('open'),
    events$: events.asObservable(),
    reconnected$: new Subject<void>().asObservable(),
    emit: (event: FlowEvent) => events.next(event),
    connect: vi.fn(),
    disconnect: vi.fn(),
  };
}

function fakeThemeService() {
  return { isDark: signal(true), toggle: vi.fn() };
}

// The refresh is behind `auditTime`, whose timer is scheduled the moment the event arrives, so
// the fake clock has to be in place before emitting, not after.
async function emitAndAwaitRefresh(
  emit: () => void,
  fixture: { detectChanges: () => void },
): Promise<void> {
  vi.useFakeTimers({
    toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'],
  });
  emit();
  vi.advanceTimersByTime(SSE_REFRESH_AUDIT_MS + 100);
  vi.useRealTimers();
  await Promise.resolve();
  fixture.detectChanges();
}

describe('App', () => {
  let httpMock: HttpTestingController;

  function setup(initiallyNarrow: boolean) {
    localStorage.clear(); // isolate LanguageService's default (pt-BR) across tests
    const { fake, emitNarrow } = fakeBreakpointObserver(initiallyNarrow);
    const sse = fakeSseService();
    TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter(TEST_ROUTES),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: BreakpointObserver, useValue: fake },
        { provide: SseService, useValue: sse },
        { provide: ThemeService, useValue: fakeThemeService() },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(App);
    return { fixture, emitNarrow, sse };
  }

  function flushShellRequests() {
    httpMock.expectOne('api/config').flush({ slowThresholdMicros: 250_000, version: '0.1.0' });
    httpMock.expectOne('api/traces/live').flush([]);
  }

  afterEach(() => {
    httpMock?.verify();
  });

  describe('moving around by keyboard', () => {
    async function open(url: string) {
      const harness = setup(false);
      await TestBed.inject(Router).navigateByUrl(url);
      await harness.fixture.whenStable();
      flushShellRequests();
      await harness.fixture.whenStable();
      return harness.fixture.nativeElement as HTMLElement;
    }

    it('starts with a link that skips to the main content, and moves the focus there', async () => {
      const page = await open('/history');
      const skipLink = page.querySelector<HTMLAnchorElement>('a');

      expect(skipLink?.classList.contains('app-skip-link')).toBe(true);
      skipLink!.click();

      expect(document.activeElement?.id).toBe('main-content');
    });

    it('does not move the focus when the page loads for the first time', async () => {
      await open('/history');

      expect(document.activeElement).toBe(document.body);
    });

    it('moves the focus to the title of the new screen when the path changes', async () => {
      const page = await open('/history');

      await TestBed.inject(Router).navigateByUrl('/components');
      await TestBed.inject(Router).navigateByUrl('/components?x=1');
      await TestBed.inject(Router).navigateByUrl('/runner');
      await TestBed.inject(ApplicationRef).whenStable();

      const title = page.querySelector<HTMLElement>('.app-topbar__title')!;
      expect(title.getAttribute('tabindex')).toBe('-1');
      expect(document.activeElement).toBe(title);
    });

    it('leaves the focus where it is when only the query string changes', async () => {
      const page = await open('/history');
      const language = page.querySelector<HTMLButtonElement>('[lang="en"]')!;
      language.focus();

      await TestBed.inject(Router).navigateByUrl('/history?status=Error');

      expect(document.activeElement).toBe(language);
    });
  });

  describe('announcing to a screen reader what changes by itself', () => {
    function completedTrace(route: string, status: 'Success' | 'Error' | 'Cancelled'): FlowEvent {
      return {
        eventId: 1,
        type: 'TraceCompleted',
        traceId: `trace-${route}`,
        timestamp: '2026-12-02T12:00:00Z',
        trace: {
          traceId: `trace-${route}`,
          method: 'GET',
          routeTemplate: route,
          status,
          startedAt: '2026-12-02T12:00:00Z',
          spanCount: 1,
          truncated: false,
        } as FlowEvent['trace'],
      };
    }

    async function openWithAnAnnouncer() {
      const harness = setup(false);
      await harness.fixture.whenStable();
      flushShellRequests();
      await harness.fixture.whenStable();
      const announce = vi.spyOn(TestBed.inject(LiveAnnouncer), 'announce');
      return { ...harness, announce };
    }

    function emitAndLetTheWindowPass(emit: () => void): void {
      vi.useFakeTimers({
        toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'],
      });
      emit();
      vi.advanceTimersByTime(ANNOUNCEMENT_WINDOW_MS + 100);
      vi.useRealTimers();
    }

    it('says which route ended and how, in the language of the panel', async () => {
      const { sse, announce } = await openWithAnAnnouncer();

      emitAndLetTheWindowPass(() => sse.emit(completedTrace('/api/orders/{id}', 'Error')));
      await Promise.resolve();
      httpMock.match('api/traces/live').forEach((request) => request.flush([]));

      expect(announce).toHaveBeenCalledTimes(1);
      expect(announce.mock.calls[0][0]).toBe('GET /api/orders/{id}: Erro');
    });

    it('announces a burst of finished requests once, not once per request', async () => {
      const { sse, announce } = await openWithAnAnnouncer();

      emitAndLetTheWindowPass(() => {
        for (let request = 0; request < 10; request++) {
          sse.emit(completedTrace(`/api/items/${request}`, 'Success'));
        }
      });
      await Promise.resolve();
      httpMock.match('api/traces/live').forEach((request) => request.flush([]));

      expect(announce).toHaveBeenCalledTimes(1);
    });

    it('says that a request the client aborted was cancelled', async () => {
      const { sse, announce } = await openWithAnAnnouncer();

      emitAndLetTheWindowPass(() => sse.emit(completedTrace('/aborted', 'Cancelled')));
      await Promise.resolve();
      httpMock.match('api/traces/live').forEach((request) => request.flush([]));

      expect(announce.mock.calls[0][0]).toBe('GET /aborted: Cancelado');
    });
  });

  describe('when the trace storage has no tables', () => {
    it('shows an alert with the sentence of the 503 in both languages, and takes it away once the storage answers', async () => {
      const { fixture } = setup(false);
      await TestBed.inject(Router).navigateByUrl('/');
      await fixture.whenStable();
      flushShellRequests();
      await fixture.whenStable();
      const status = TestBed.inject(StorageStatusService);
      const banner = () => fixture.nativeElement.querySelector('.app-storage-banner');
      expect(banner()).toBeNull();

      status.reportMissingSchema('api/traces');
      await fixture.whenStable();

      expect(banner()?.getAttribute('role')).toBe('alert');
      expect(banner()?.textContent?.trim()).toBe(
        'O armazenamento de traces ainda não tem as tabelas. Ligue o AutoCreateSchema ou rode o script do schema do storage, como explica o README do storage.',
      );

      fixture.componentInstance.setLanguage('en');
      await fixture.whenStable();

      expect(banner()?.textContent?.trim()).toBe(
        'The trace storage has no tables yet. Turn on AutoCreateSchema, or run the schema script of the storage, as the README of the storage explains.',
      );

      status.reportAnswered('api/traces');
      await fixture.whenStable();

      expect(banner()).toBeNull();
    });
  });

  it('should create the app', async () => {
    const { fixture } = setup(false);
    await fixture.whenStable();
    flushShellRequests();
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('renders the current route title and a link to each feature route', async () => {
    const { fixture } = setup(false);
    await TestBed.inject(Router).navigateByUrl('/');
    await fixture.whenStable();
    flushShellRequests();
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;

    // pt-BR is the default language, so the title renders translated, not the raw "Flow".
    expect(compiled.querySelector('.app-topbar__title')?.textContent).toContain('Fluxo');
    expect(compiled.querySelector('a[href="/"]')).toBeTruthy();
    expect(compiled.querySelector('a[href="/history"]')).toBeTruthy();
    expect(compiled.querySelector('a[href="/components"]')).toBeTruthy();
    expect(compiled.querySelector('a[href="/runner"]')).toBeTruthy();
  });

  it('marks the "Fluxo" nav item active only on "/", never on another route (M8)', async () => {
    localStorage.clear();
    const { fake } = fakeBreakpointObserver(false);
    const sse = fakeSseService();
    TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([
          { path: '', component: StubPageComponent, data: { title: 'nav.flow' } },
          { path: 'history', component: StubPageComponent, data: { title: 'nav.history' } },
        ]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: BreakpointObserver, useValue: fake },
        { provide: SseService, useValue: sse },
        { provide: ThemeService, useValue: fakeThemeService() },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl('/');
    await fixture.whenStable();
    flushShellRequests();
    await fixture.whenStable();

    const flowNavItem = (): Element | null =>
      (fixture.nativeElement as HTMLElement).querySelector('a.app-rail__item[href="/"]');

    expect(flowNavItem()?.classList.contains('app-rail__item--active')).toBe(true);

    await TestBed.inject(Router).navigateByUrl('/history');
    await fixture.whenStable();

    expect(flowNavItem()?.classList.contains('app-rail__item--active')).toBe(false);
  });

  it('wraps the nav links in a <nav> landmark and marks the active route with aria-current', async () => {
    localStorage.clear();
    const { fake } = fakeBreakpointObserver(false);
    const sse = fakeSseService();
    TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([
          { path: '', component: StubPageComponent, data: { title: 'nav.flow' } },
          { path: 'history', component: StubPageComponent, data: { title: 'nav.history' } },
        ]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: BreakpointObserver, useValue: fake },
        { provide: SseService, useValue: sse },
        { provide: ThemeService, useValue: fakeThemeService() },
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl('/');
    await fixture.whenStable();
    flushShellRequests();
    await fixture.whenStable();

    const compiled = fixture.nativeElement as HTMLElement;
    const nav = compiled.querySelector('nav');
    expect(nav).not.toBeNull();
    expect(nav?.querySelector('a[href="/"]')).toBeTruthy();

    const flowNavItem = (): Element | null => compiled.querySelector('a.app-rail__item[href="/"]');
    const historyNavItem = (): Element | null =>
      compiled.querySelector('a.app-rail__item[href="/history"]');

    expect(flowNavItem()?.getAttribute('aria-current')).toBe('page');
    expect(historyNavItem()?.getAttribute('aria-current')).toBeNull();

    await TestBed.inject(Router).navigateByUrl('/history');
    await fixture.whenStable();

    expect(flowNavItem()?.getAttribute('aria-current')).toBeNull();
    expect(historyNavItem()?.getAttribute('aria-current')).toBe('page');
  });

  it('docks the rail open by default on a wide viewport, with the hamburger also present', async () => {
    const { fixture } = setup(false);
    await fixture.whenStable();
    flushShellRequests();
    await fixture.whenStable();

    expect(fixture.componentInstance.isNarrow()).toBe(false);
    expect(fixture.componentInstance.sidenavOpened()).toBe(true);
    expect(fixture.nativeElement.querySelector('.app-topbar__hamburger')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('.app-rail')).not.toBeNull();
  });

  it('fully hides and reopens the rail via the hamburger on a wide viewport', async () => {
    const { fixture } = setup(false);
    await fixture.whenStable();
    flushShellRequests();
    await fixture.whenStable();

    expect(fixture.componentInstance.sidenavOpened()).toBe(true);
    fixture.componentInstance.toggleSidenav();
    expect(fixture.componentInstance.sidenavOpened()).toBe(false);
    fixture.componentInstance.toggleSidenav();
    expect(fixture.componentInstance.sidenavOpened()).toBe(true);
  });

  it('switches to an overlay rail, closed by default, below the breakpoint', async () => {
    const { fixture, emitNarrow } = setup(false);
    await fixture.whenStable();
    flushShellRequests();
    await fixture.whenStable();

    emitNarrow(true);
    await fixture.whenStable();

    expect(fixture.componentInstance.isNarrow()).toBe(true);
    expect(fixture.componentInstance.sidenavOpened()).toBe(false);
    expect(fixture.nativeElement.querySelector('.app-topbar__hamburger')).not.toBeNull();
  });

  it('toggles the overlay rail via the hamburger button below the breakpoint', async () => {
    const { fixture } = setup(true);
    await fixture.whenStable();
    flushShellRequests();
    await fixture.whenStable();

    expect(fixture.componentInstance.sidenavOpened()).toBe(false);
    fixture.componentInstance.toggleSidenav();
    expect(fixture.componentInstance.sidenavOpened()).toBe(true);
    fixture.componentInstance.toggleSidenav();
    expect(fixture.componentInstance.sidenavOpened()).toBe(false);
  });

  it('defaults to pt-BR and re-translates the shell when the language toggle is used', async () => {
    const { fixture } = setup(false);
    await TestBed.inject(Router).navigateByUrl('/');
    await fixture.whenStable();
    flushShellRequests();
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;

    expect(fixture.componentInstance.activeLanguage()).toBe('pt-BR');
    expect(compiled.querySelector('.app-topbar__title')?.textContent).toContain('Fluxo');

    fixture.componentInstance.setLanguage('en');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.componentInstance.activeLanguage()).toBe('en');
    expect(compiled.querySelector('.app-topbar__title')?.textContent).toContain('Flow');
  });

  it('toggles the theme via the injected ThemeService', async () => {
    const { fixture } = setup(false);
    await fixture.whenStable();
    flushShellRequests();
    await fixture.whenStable();

    fixture.componentInstance.toggleTheme();

    expect(TestBed.inject(ThemeService).toggle).toHaveBeenCalled();
  });

  it('reads the rail version from GET /config, not a build-time constant', async () => {
    const { fixture } = setup(false);
    await fixture.whenStable();
    flushShellRequests();
    await fixture.whenStable();

    expect(fixture.componentInstance.version()).toBe('0.1.0');
    expect(fixture.nativeElement.querySelector('.app-rail__logo')?.textContent).toContain('v0.1.0');
  });

  it('shows the in-progress count fetched from GET /traces/live', async () => {
    const { fixture } = setup(false);
    await fixture.whenStable();
    httpMock.expectOne('api/config').flush({ slowThresholdMicros: 250_000, version: '0.1.0' });
    httpMock.expectOne('api/traces/live').flush([{ traceId: 't1' } as never]);
    await fixture.whenStable();

    expect(fixture.componentInstance.inProgressCount()).toBe(1);
  });

  it('keeps refreshing the in-progress count after GET /traces/live fails', async () => {
    const { fixture, sse } = setup(false);
    await fixture.whenStable();
    httpMock.expectOne('api/config').flush({ slowThresholdMicros: 250_000, version: '0.1.0' });
    httpMock.expectOne('api/traces/live').flush([{ traceId: 't1' } as never]);
    await fixture.whenStable();
    expect(fixture.componentInstance.inProgressCount()).toBe(1);

    await emitAndAwaitRefresh(
      () =>
        sse.emit({
          eventId: 1,
          type: 'TraceCompleted',
          traceId: 't1',
          timestamp: '2026-01-01T00:00:00Z',
        }),
      fixture,
    );
    httpMock
      .expectOne('api/traces/live')
      .error(new ProgressEvent('error'), { status: 0, statusText: 'Unknown Error' });
    await fixture.whenStable();

    expect(fixture.componentInstance.inProgressCount()).toBe(1);

    await emitAndAwaitRefresh(
      () =>
        sse.emit({
          eventId: 2,
          type: 'TraceStarted',
          traceId: 't2',
          timestamp: '2026-01-01T00:00:01Z',
        }),
      fixture,
    );
    httpMock
      .expectOne('api/traces/live')
      .flush([{ traceId: 't2' } as never, { traceId: 't3' } as never]);
    await fixture.whenStable();

    expect(fixture.componentInstance.inProgressCount()).toBe(2);
  });

  it('announces the SSE connection chip with aria-live="polite", regardless of connection state', async () => {
    const { fixture, sse } = setup(false);
    await fixture.whenStable();
    flushShellRequests();
    await fixture.whenStable();

    const chip = (): Element | null => fixture.nativeElement.querySelector('.naf-chip');

    expect(chip()?.getAttribute('aria-live')).toBe('polite');

    sse.state.set('connecting');
    fixture.detectChanges();
    expect(chip()?.getAttribute('aria-live')).toBe('polite');

    sse.state.set('closed');
    fixture.detectChanges();
    expect(chip()?.getAttribute('aria-live')).toBe('polite');
  });

  it('coalesces a burst of trace events into at most one extra GET /traces/live call (A2)', async () => {
    const { fixture, sse } = setup(false);
    await fixture.whenStable();
    httpMock.expectOne('api/config').flush({ slowThresholdMicros: 250_000, version: '0.1.0' });
    httpMock.expectOne('api/traces/live').flush([]);
    await fixture.whenStable();

    vi.useFakeTimers({
      toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'],
    });
    for (let i = 0; i < 10; i++) {
      sse.emit({
        eventId: i,
        type: 'TraceCompleted',
        traceId: `t${i}`,
        timestamp: '2026-01-01T00:00:00Z',
      });
    }

    vi.advanceTimersByTime(1500);
    vi.useRealTimers();
    await Promise.resolve();
    fixture.detectChanges();

    const liveRequests = httpMock.match('api/traces/live');
    expect(liveRequests.length).toBeLessThanOrEqual(1);
    liveRequests.forEach((req) => req.flush([{ traceId: 't9' } as never]));
  });
});
