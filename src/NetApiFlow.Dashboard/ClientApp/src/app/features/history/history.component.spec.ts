import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { HistoryComponent } from './history.component';
import { PagedResult, FlowTraceSummary } from '../../core/models';
import { LanguageService } from '../../core/i18n/language.service';

@Component({ template: '', selector: 'app-diff-dummy' })
class DiffDummyComponent {}

const EMPTY_PAGE: PagedResult<FlowTraceSummary> = { items: [], totalCount: 0 };

function makeSummary(traceId: string, overrides: Partial<FlowTraceSummary> = {}): FlowTraceSummary {
  return {
    traceId,
    method: 'GET',
    routeTemplate: '/api/orders/{id}',
    httpStatus: 200,
    status: 'Success',
    startedAt: '2026-01-01T00:00:00.000000Z',
    durationMicros: 100,
    truncated: false,
    ...overrides,
  };
}
const CONFIG = {
  slowThresholdMicros: 250_000,
  version: '0.1.0',
  tailSamplingEnabled: false,
  successSampleRate: 0.1,
};

describe('HistoryComponent', () => {
  let httpMock: HttpTestingController;
  let harness: RouterTestingHarness;

  async function mount(url = '/history'): Promise<HistoryComponent> {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'history', component: HistoryComponent },
          { path: 'diff', component: DiffDummyComponent },
        ]),
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create(url);
    return harness.routeDebugElement!.componentInstance as HistoryComponent;
  }

  function flushConfig(config = CONFIG): void {
    httpMock.expectOne('api/config').flush(config);
  }

  function flushTraces(page: PagedResult<FlowTraceSummary> = EMPTY_PAGE) {
    return httpMock.expectOne((request) => request.url === 'api/traces').flush(page);
  }

  afterEach(() => {
    httpMock.verify();
    vi.useRealTimers();
  });

  it('reads the initial filters from the query string and fetches page 1', async () => {
    const component = await mount('/history?status=Error&method=POST');
    flushConfig();

    const req = httpMock.expectOne(
      (request) =>
        request.url === 'api/traces' &&
        request.params.get('status') === 'Error' &&
        request.params.get('method') === 'POST' &&
        request.params.get('page') === '1',
    );
    req.flush(EMPTY_PAGE);
    await harness.fixture.whenStable();

    expect(component.filters().status).toBe('Error');
    expect(component.filters().method).toBe('POST');
  });

  it('turns an emptied route/tenant input into no filter at all (H6)', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    vi.useFakeTimers({
      toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'],
    });
    component.onRouteInput({ target: { value: '/api/orders' } } as unknown as Event);
    vi.advanceTimersByTime(300);
    await Promise.resolve();
    harness.detectChanges();
    httpMock.expectOne((r) => r.params.get('route') === '/api/orders').flush(EMPTY_PAGE);
    await Promise.resolve();
    harness.detectChanges();

    component.onRouteInput({ target: { value: '' } } as unknown as Event);
    vi.advanceTimersByTime(300);
    await Promise.resolve();
    harness.detectChanges();

    const req = httpMock.expectOne(() => true);
    expect(req.request.params.has('route')).toBe(false);
    req.flush(EMPTY_PAGE);
  });

  it('"slow only" sends minDurationMicros equal to the configured threshold', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.toggleSlowOnly();
    await harness.fixture.whenStable();

    const req = httpMock.expectOne((r) => r.params.get('minDurationMicros') === '250000');
    req.flush(EMPTY_PAGE);
  });

  it('converts the min-duration field from ms to microseconds', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.onMinDurationChange({ target: { value: '250' } } as unknown as Event);
    await harness.fixture.whenStable();

    const req = httpMock.expectOne((r) => r.params.get('minDurationMicros') === '250000');
    req.flush(EMPTY_PAGE);
  });

  it('computes `from` for a period preset off the current clock', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    vi.useFakeTimers({
      toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'],
    });
    vi.setSystemTime(new Date('2026-10-21T17:30:00.000Z'));
    component.selectPeriodPreset('1h');
    await Promise.resolve();
    harness.detectChanges();

    const req = httpMock.expectOne((r) => r.params.get('from') === '2026-10-21T16:30:00.000Z');
    expect(req.request.params.has('to')).toBe(false);
    req.flush(EMPTY_PAGE);
  });

  it('resets to page 1 whenever a filter changes', async () => {
    const component = await mount();
    flushConfig();
    httpMock.expectOne(() => true).flush({ items: [], totalCount: 200 });
    await harness.fixture.whenStable();

    component.setPage(3);
    await harness.fixture.whenStable();
    httpMock.expectOne((r) => r.params.get('page') === '3').flush({ items: [], totalCount: 200 });
    await harness.fixture.whenStable();

    component.setStatus('Error');
    await harness.fixture.whenStable();

    const req = httpMock.expectOne((r) => r.params.get('status') === 'Error');
    expect(req.request.params.get('page')).toBe('1');
    req.flush(EMPTY_PAGE);
  });

  it('always reflects the latest filter, never a stale page that arrives after a newer one (M4)', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.setStatus('Error');
    await harness.fixture.whenStable();
    const firstReq = httpMock.expectOne((r) => r.params.get('status') === 'Error');

    component.setStatus('Success');
    await harness.fixture.whenStable();

    // `switchMap` (M4) unsubscribes the first (now stale) filter's request the moment the
    // second one starts.
    expect(firstReq.cancelled).toBe(true);

    const secondReq = httpMock.expectOne((r) => r.params.get('status') === 'Success');
    secondReq.flush({ items: [makeSummary('t-success')], totalCount: 1 });
    await harness.fixture.whenStable();

    httpMock.expectOne((r) => r.url === 'api/deploys').flush([]);

    expect(component.result()?.items.map((trace) => trace.traceId)).toEqual(['t-success']);
  });

  it('shows the "no executions yet" message only when there is no active filter', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    expect(component.viewState()).toBe('empty-none');
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('Nenhuma execução registrada ainda');
  });

  it('shows the "no match" message when a filter is active and the page is empty', async () => {
    const component = await mount('/history?status=Error');
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    expect(component.viewState()).toBe('empty-filtered');
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('Nenhuma execução com esses filtros');
  });

  it('shows an explicit error state with the underlying message when the request fails', async () => {
    await mount();
    flushConfig();
    httpMock
      .expectOne(() => true)
      .flush('boom', { status: 503, statusText: 'Service Unavailable' });
    await harness.fixture.whenStable();

    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain(
      'Não foi possível carregar o histórico',
    );
    expect(harness.routeNativeElement?.textContent).toContain('503');
  });

  it('moves to the next page without resetting the active filters', async () => {
    const component = await mount();
    flushConfig();
    httpMock.expectOne(() => true).flush({ items: [], totalCount: 200 });
    await harness.fixture.whenStable();

    component.setMethod('GET');
    await harness.fixture.whenStable();
    httpMock.expectOne(() => true).flush({ items: [], totalCount: 200 });
    await harness.fixture.whenStable();

    component.setPage(2);
    await harness.fixture.whenStable();

    const req = httpMock.expectOne(
      (request) => request.params.get('page') === '2' && request.params.get('method') === 'GET',
    );
    req.flush(EMPTY_PAGE);
  });

  it('changing the page size resets to page 1', async () => {
    const component = await mount();
    flushConfig();
    httpMock.expectOne(() => true).flush({ items: [], totalCount: 200 });
    await harness.fixture.whenStable();

    component.setPage(2);
    await harness.fixture.whenStable();
    httpMock.expectOne((r) => r.params.get('page') === '2').flush({ items: [], totalCount: 200 });
    await harness.fixture.whenStable();

    component.setPageSize({ target: { value: '20' } } as unknown as Event);
    await harness.fixture.whenStable();

    const req = httpMock.expectOne(
      (request) => request.params.get('pageSize') === '20' && request.params.get('page') === '1',
    );
    req.flush(EMPTY_PAGE);
  });

  it('first click on a column sorts duration/startedAt descending and the rest ascending', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.toggleSort('duration');
    await harness.fixture.whenStable();
    httpMock
      .expectOne((r) => r.params.get('sort') === 'duration' && r.params.get('order') === 'desc')
      .flush(EMPTY_PAGE);
    await harness.fixture.whenStable();

    component.toggleSort('route');
    await harness.fixture.whenStable();
    const req = httpMock.expectOne(
      (r) => r.params.get('sort') === 'route' && r.params.get('order') === 'asc',
    );
    req.flush(EMPTY_PAGE);
  });

  it.each([
    ['pt-BR', 0, '0 resultados'],
    ['pt-BR', 1, '1 resultado'],
    ['pt-BR', 2, '2 resultados'],
    ['en', 0, '0 results'],
    ['en', 1, '1 result'],
    ['en', 2, '2 results'],
  ] as const)(
    'counts the results in %s with the singular for exactly one (%i)',
    async (language, count, expected) => {
      await mount();
      const languageService = TestBed.inject(LanguageService);
      languageService.setLanguage(language);
      try {
        flushConfig();
        flushTraces({ items: [], totalCount: count });
        await harness.fixture.whenStable();
        httpMock.match((r) => r.url === 'api/deploys').forEach((request) => request.flush([]));
        await harness.fixture.whenStable();

        const counter = harness.routeNativeElement!.querySelector('.history__results-count');

        expect(counter!.textContent!.trim()).toBe(expected);
      } finally {
        languageService.setLanguage('pt-BR');
      }
    },
  );

  describe('the status radiogroup, by keyboard', () => {
    async function mountWithTheStatusGroup(): Promise<HTMLButtonElement[]> {
      await mount();
      flushConfig();
      flushTraces({ items: [makeSummary('t1')], totalCount: 1 });
      await harness.fixture.whenStable();
      httpMock.match((r) => r.url === 'api/deploys').forEach((request) => request.flush([]));
      await harness.fixture.whenStable();
      const group = harness.routeNativeElement!.querySelector(
        '[aria-labelledby="history-status-label"]',
      )!;
      return Array.from(group.querySelectorAll<HTMLButtonElement>('[role="radio"]'));
    }

    function press(target: HTMLElement, key: string): void {
      target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
    }

    function answerTheRefetch(): void {
      httpMock.match((r) => r.url === 'api/traces').forEach((request) => request.flush(EMPTY_PAGE));
      httpMock.match((r) => r.url === 'api/deploys').forEach((request) => request.flush([]));
    }

    it('moves the selection and the focus to the next radio with the right arrow', async () => {
      const radios = await mountWithTheStatusGroup();
      radios[0].focus();

      press(radios[0], 'ArrowRight');
      await harness.fixture.whenStable();
      answerTheRefetch();

      expect(radios[1].getAttribute('aria-checked')).toBe('true');
      expect(document.activeElement).toBe(radios[1]);
    });

    it('wraps from the first radio to the last with the left arrow', async () => {
      const radios = await mountWithTheStatusGroup();
      radios[0].focus();

      press(radios[0], 'ArrowLeft');
      await harness.fixture.whenStable();
      answerTheRefetch();

      expect(radios[radios.length - 1].getAttribute('aria-checked')).toBe('true');
      expect(document.activeElement).toBe(radios[radios.length - 1]);
    });

    it('lets Tab reach only the selected radio of the group', async () => {
      const radios = await mountWithTheStatusGroup();

      expect(radios.map((radio) => radio.tabIndex)).toEqual(
        radios.map((_, i) => (i === 0 ? 0 : -1)),
      );
    });
  });

  it('puts the focus back on the sort button of the column that was sorted, once the rows are back', async () => {
    await mount();
    flushConfig();
    flushTraces({ items: [makeSummary('t1')], totalCount: 1 });
    await harness.fixture.whenStable();
    httpMock.expectOne((r) => r.url === 'api/deploys').flush([]);
    await harness.fixture.whenStable();
    const sortButton = (field: string) =>
      harness.routeNativeElement!.querySelector<HTMLButtonElement>(
        `.history__col-${field} .naf-sort-btn`,
      )!;

    sortButton('route').focus();
    sortButton('route').click();
    await harness.fixture.whenStable();
    httpMock
      .expectOne((r) => r.params.get('sort') === 'route')
      .flush({ items: [makeSummary('t1')], totalCount: 1 });
    await harness.fixture.whenStable();

    expect(document.activeElement).toBe(sortButton('route'));
  });

  it('clicking the active column again flips its direction', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.toggleSort('duration');
    await harness.fixture.whenStable();
    httpMock.expectOne((r) => r.params.get('order') === 'desc').flush(EMPTY_PAGE);
    await harness.fixture.whenStable();

    component.toggleSort('duration');
    await harness.fixture.whenStable();

    const req = httpMock.expectOne(
      (r) => r.params.get('sort') === 'duration' && r.params.get('order') === 'asc',
    );
    req.flush(EMPTY_PAGE);
  });

  it('reflects the active sort column and direction in aria-sort', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    expect(component.sortAriaSort('startedAt')).toBe('descending');
    expect(component.sortAriaSort('duration')).toBe('none');

    component.toggleSort('duration');
    await harness.fixture.whenStable();
    httpMock.expectOne(() => true).flush(EMPTY_PAGE);
    await harness.fixture.whenStable();

    expect(component.sortAriaSort('duration')).toBe('descending');
    expect(component.sortAriaSort('startedAt')).toBe('none');
  });

  it('sorting resets to page 1 and keeps the active filters', async () => {
    const component = await mount();
    flushConfig();
    httpMock.expectOne(() => true).flush({ items: [], totalCount: 200 });
    await harness.fixture.whenStable();

    component.setMethod('GET');
    await harness.fixture.whenStable();
    httpMock.expectOne(() => true).flush({ items: [], totalCount: 200 });
    await harness.fixture.whenStable();

    component.setPage(2);
    await harness.fixture.whenStable();
    httpMock.expectOne((r) => r.params.get('page') === '2').flush({ items: [], totalCount: 200 });
    await harness.fixture.whenStable();

    component.toggleSort('duration');
    await harness.fixture.whenStable();

    const req = httpMock.expectOne(
      (r) =>
        r.params.get('sort') === 'duration' &&
        r.params.get('page') === '1' &&
        r.params.get('method') === 'GET',
    );
    req.flush(EMPTY_PAGE);
  });

  it('reads a valid sort/order from the query string on mount', async () => {
    const valid = await mount('/history?sort=duration&order=asc');
    flushConfig();
    httpMock
      .expectOne((r) => r.params.get('sort') === 'duration' && r.params.get('order') === 'asc')
      .flush(EMPTY_PAGE);
    await harness.fixture.whenStable();
    expect(valid.filters().sort).toBe('duration');
    expect(valid.filters().order).toBe('asc');
  });

  it('falls back to the default sort when the query string has an invalid value', async () => {
    const invalid = await mount('/history?sort=bogus&order=sideways');
    flushConfig();
    httpMock.expectOne((r) => !r.params.has('sort') && !r.params.has('order')).flush(EMPTY_PAGE);
    await harness.fixture.whenStable();
    expect(invalid.filters().sort).toBeUndefined();
    expect(invalid.filters().order).toBeUndefined();
    expect(invalid.activeSort()).toBe('startedAt');
    expect(invalid.activeOrder()).toBe('desc');
  });

  it('shows the tail-sampling banner when the backend reports it enabled', async () => {
    await mount();
    flushConfig({ ...CONFIG, tailSamplingEnabled: true, successSampleRate: 0.1 });
    flushTraces();
    await harness.fixture.whenStable();
    harness.detectChanges();

    const banner = harness.fixture.nativeElement.querySelector('.history__tail-sampling-banner');
    expect(banner).not.toBeNull();
    expect(banner!.textContent).toContain('10%');
  });

  it('hides the tail-sampling banner when the backend reports it disabled', async () => {
    await mount();
    flushConfig({ ...CONFIG, tailSamplingEnabled: false });
    flushTraces();
    await harness.fixture.whenStable();
    harness.detectChanges();

    expect(
      harness.fixture.nativeElement.querySelector('.history__tail-sampling-banner'),
    ).toBeNull();
  });

  it('tints a successful trace green even when it answered with a 404 (not the HTTP code)', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    const notFoundButSuccessful = makeSummary('t1', { status: 'Success', httpStatus: 404 });

    expect(component.rowStatusTintClass(notFoundButSuccessful)).toBe(
      'history__status-pill--success',
    );
    expect(component.rowStateLabelKey(notFoundButSuccessful)).toBe('node.state.completed');
  });

  it('still tints a thrown-exception trace red regardless of its HTTP code', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    const threwWith200 = makeSummary('t1', { status: 'Error', httpStatus: 200 });

    expect(component.rowStatusTintClass(threwWith200)).toBe('history__status-pill--danger');
    expect(component.rowStateLabelKey(threwWith200)).toBe('node.state.error');
  });

  it('cannot compare with fewer than 2 executions selected', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.toggleSelection(makeSummary('t1'));

    expect(component.canCompare()).toBe(false);
  });

  it('can compare once exactly 2 executions are selected', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.toggleSelection(makeSummary('t1'));
    component.toggleSelection(makeSummary('t2'));

    expect(component.canCompare()).toBe(true);
    expect(component.selectedTraces().map((trace) => trace.traceId)).toEqual(['t1', 't2']);
  });

  it('drops the oldest selection (FIFO) when a 3rd execution is picked', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.toggleSelection(makeSummary('t1'));
    component.toggleSelection(makeSummary('t2'));
    component.toggleSelection(makeSummary('t3'));

    expect(component.selectedTraces().map((trace) => trace.traceId)).toEqual(['t2', 't3']);
    expect(component.canCompare()).toBe(true);
  });

  describe('picking a third execution to compare', () => {
    async function mountWithThreeRows(): Promise<HTMLElement> {
      await mount();
      flushConfig();
      flushTraces({
        items: [makeSummary('t1'), makeSummary('t2'), makeSummary('t3')],
        totalCount: 3,
      });
      await harness.fixture.whenStable();
      httpMock.expectOne((r) => r.url === 'api/deploys').flush([]);
      await harness.fixture.whenStable();
      return harness.routeNativeElement as HTMLElement;
    }

    function checkbox(page: HTMLElement, index: number): HTMLInputElement {
      return page.querySelectorAll<HTMLInputElement>('input[type=checkbox]')[index];
    }

    function notice(page: HTMLElement): string | undefined {
      return page.querySelector('.history__selection-notice')?.textContent?.trim();
    }

    it('says the oldest execution was unchecked, instead of unchecking it in silence', async () => {
      const page = await mountWithThreeRows();

      for (const index of [0, 1, 2]) {
        checkbox(page, index).click();
        await harness.fixture.whenStable();
      }

      expect(checkbox(page, 0).checked).toBe(false);
      expect(notice(page)).toBe(
        'Só dá para comparar duas execuções por vez: a mais antiga foi desmarcada.',
      );
      expect(page.querySelector('.history__selection-notice')?.getAttribute('role')).toBe('status');
    });

    it('says nothing while two or fewer executions are selected', async () => {
      const page = await mountWithThreeRows();

      checkbox(page, 0).click();
      checkbox(page, 1).click();
      await harness.fixture.whenStable();

      expect(notice(page)).toBeUndefined();
    });

    it('stops saying it once the selection changes again', async () => {
      const page = await mountWithThreeRows();
      for (const index of [0, 1, 2]) {
        checkbox(page, index).click();
        await harness.fixture.whenStable();
      }

      checkbox(page, 1).click();
      await harness.fixture.whenStable();

      expect(notice(page)).toBeUndefined();
    });
  });

  it('names the "Slow only" switch once, by the label that the page shows', async () => {
    await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();
    const page = harness.routeNativeElement as HTMLElement;
    const slowOnly = page.querySelector<HTMLButtonElement>('#history-slow-only')!;

    expect(slowOnly.hasAttribute('aria-label')).toBe(false);
    expect([...slowOnly.labels!].map((label) => label.textContent?.trim())).toContain('Só lentas');
    const mentions = [...page.querySelectorAll('*')].filter((element) =>
      [...element.childNodes].some(
        (node) => node.nodeType === Node.TEXT_NODE && node.textContent?.includes('Só lentas'),
      ),
    );
    expect(mentions).toHaveLength(1);
  });

  it('unselects an execution clicked a second time', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.toggleSelection(makeSummary('t1'));
    component.toggleSelection(makeSummary('t1'));

    expect(component.selectedTraces()).toEqual([]);
    expect(component.isSelected('t1')).toBe(false);
  });

  it('warns (without blocking) when the two selected executions are not the same route', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.toggleSelection(makeSummary('t1', { routeTemplate: '/api/orders/{id}' }));
    component.toggleSelection(makeSummary('t2', { method: 'POST', routeTemplate: '/api/orders' }));

    expect(component.compareRouteMismatch()).toBe(true);
    expect(component.canCompare()).toBe(true);
  });

  it('fetches deploy markers reaching epoch/now at the edges of the only page, and interleaves them when sorted by startedAt', async () => {
    vi.useFakeTimers({
      toFake: ['setTimeout', 'clearTimeout', 'setInterval', 'clearInterval', 'Date'],
    });
    vi.setSystemTime(new Date('2026-11-13T13:00:00.000Z'));

    const component = await mount();
    flushConfig();
    const page: PagedResult<FlowTraceSummary> = {
      items: [
        makeSummary('newer', { startedAt: '2026-11-13T12:00:00.000000Z' }),
        makeSummary('older', { startedAt: '2026-11-13T10:00:00.000000Z' }),
      ],
      totalCount: 2,
    };
    httpMock.expectOne((r) => r.url === 'api/traces').flush(page);
    await Promise.resolve();
    harness.detectChanges();

    const deploysReq = httpMock.expectOne((r) => r.url === 'api/deploys');
    expect(deploysReq.request.params.get('from')).toBe('1970-01-01T00:00:00.000Z');
    expect(deploysReq.request.params.get('to')).toBe('2026-11-13T13:00:00.000Z');
    deploysReq.flush([{ id: 'd1', timestamp: '2026-11-13T11:00:00.000000Z', label: 'v1.4.2' }]);
    await Promise.resolve();
    harness.detectChanges();

    const rows = component.historyRows();
    expect(rows.map((row) => (row.kind === 'trace' ? row.trace.traceId : row.deploy.id))).toEqual([
      'newer',
      'd1',
      'older',
    ]);
    expect(harness.routeNativeElement?.textContent).toContain('Deploy: v1.4.2');
  });

  it('does not fetch deploy markers when sorted by a non-chronological field', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.toggleSort('duration');
    await harness.fixture.whenStable();

    httpMock
      .expectOne((r) => r.params.get('sort') === 'duration')
      .flush({ items: [makeSummary('t1')], totalCount: 1 });
    await harness.fixture.whenStable();

    httpMock.expectNone((r) => r.url === 'api/deploys');
    expect(component.deployMarkers()).toEqual([]);
  });

  it('navigates to /diff with both trace ids when comparing', async () => {
    const component = await mount();
    flushConfig();
    flushTraces();
    await harness.fixture.whenStable();

    component.toggleSelection(makeSummary('t1'));
    component.toggleSelection(makeSummary('t2'));
    component.compare();
    await harness.fixture.whenStable();

    const url = TestBed.inject(Router).url;
    expect(url).toContain('/diff');
    expect(url).toContain('a=t1');
    expect(url).toContain('b=t2');
  });
  describe('copying the trace id of a row', () => {
    const TRACE_ID = '0af7651916cd43dd8448eb211c80319c';

    function stubClipboard(writeText: ((text: string) => Promise<void>) | null): void {
      Object.defineProperty(navigator, 'clipboard', {
        configurable: true,
        value: writeText ? { writeText } : undefined,
      });
    }

    afterEach(() => Reflect.deleteProperty(navigator, 'clipboard'));

    async function copyTheSecondRow(): Promise<HTMLElement> {
      await mount();
      flushConfig();
      flushTraces({ items: [makeSummary('t1'), makeSummary(TRACE_ID)], totalCount: 2 });
      await harness.fixture.whenStable();
      httpMock.expectOne((r) => r.url === 'api/deploys').flush([]);
      await harness.fixture.whenStable();
      const page = harness.routeNativeElement as HTMLElement;
      page.querySelectorAll<HTMLButtonElement>('.history__copy')[1].click();
      await harness.fixture.whenStable();
      return page;
    }

    function outcome(page: HTMLElement): string | undefined {
      const notice = page.querySelector('.history__copy-outcome');
      expect(notice?.parentElement?.getAttribute('role')).toBe('status');
      return notice?.textContent?.trim();
    }

    it('says the id was copied', async () => {
      const writeText = vi.fn().mockResolvedValue(undefined);
      stubClipboard(writeText);

      const page = await copyTheSecondRow();

      expect(outcome(page)).toBe('ID do trace copiado.');
      expect(writeText).toHaveBeenCalledWith(TRACE_ID);
    });

    it('says it could not copy, and shows the whole id, when the browser refuses', async () => {
      stubClipboard(() => Promise.reject(new DOMException('denied', 'NotAllowedError')));

      const page = await copyTheSecondRow();

      expect(outcome(page)).toBe(`Não deu para copiar. O ID completo é ${TRACE_ID}.`);
    });

    it('says the same on a page with no clipboard, as on an HTTP address other than localhost', async () => {
      stubClipboard(null);

      const page = await copyTheSecondRow();

      expect(outcome(page)).toBe(`Não deu para copiar. O ID completo é ${TRACE_ID}.`);
    });
  });
});
