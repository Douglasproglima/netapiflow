import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { FlowDetailsPanelComponent } from './flow-details-panel.component';
import { LanguageService } from '../../../core/i18n/language.service';
import { ComponentStat, FlowSpan, FlowTraceDetail, SpanDetail } from '../../../core/models';

function makeTrace(): FlowTraceDetail {
  const spans: FlowSpan[] = [
    {
      spanId: 'root',
      parentSpanId: null,
      sequence: 0,
      component: 'OrdersController',
      operation: 'Get',
      type: 'Controller',
      startedAt: '2026-01-01T00:00:00.000000Z',
      endedAt: '2026-01-01T00:00:00.100000Z',
      durationMicros: 100_000,
      status: 'Success',
      errorType: null,
      errorMessage: null,
      isErrorOrigin: false,
      tags: {},
      logs: [],
    },
  ];

  return {
    traceId: 't1',
    method: 'GET',
    routeTemplate: '/api/orders/{id}',
    httpStatus: 200,
    status: 'Success',
    startedAt: '2026-01-01T00:00:00.000000Z',
    endedAt: '2026-01-01T00:00:00.100000Z',
    durationMicros: 100_000,
    spanCount: spans.length,
    truncated: false,
    errorMessage: null,
    tags: {},
    spans,
  };
}

function makeSpanDetail(): SpanDetail {
  return {
    span: {
      spanId: 'root',
      parentSpanId: null,
      sequence: 0,
      component: 'OrdersController',
      operation: 'Get',
      type: 'Controller',
      startedAt: '2026-01-01T00:00:00.000000Z',
      endedAt: '2026-01-01T00:00:00.100000Z',
      durationMicros: 100_000,
      status: 'Success',
      errorType: null,
      errorMessage: null,
      isErrorOrigin: false,
      tags: {},
      logs: [],
    },
    ancestors: [],
    children: [{ spanId: 'child', component: 'OrderService', operation: 'GetAsync' }],
    medianDurationMicros: 80_000,
    deltaFromMedianMicros: 20_000,
  };
}

function dbSpan(spanId: string, sequence: number): FlowSpan {
  return {
    spanId,
    parentSpanId: 'root',
    sequence,
    component: 'OrderRepository',
    operation: 'SELECT Orders',
    type: 'Database',
    startedAt: '2026-01-01T00:00:00.000000Z',
    endedAt: '2026-01-01T00:00:00.050000Z',
    durationMicros: 50_000,
    status: 'Success',
    errorType: null,
    errorMessage: null,
    isErrorOrigin: false,
    tags: {},
    logs: [],
  };
}

function makeDbSpanDetail(span: FlowSpan): SpanDetail {
  return {
    span,
    ancestors: [],
    children: [],
    medianDurationMicros: 50_000,
    deltaFromMedianMicros: 0,
  };
}

describe('FlowDetailsPanelComponent', () => {
  describe('the run that the not executed steps are compared with', () => {
    const REFERENCE = {
      traceId: 'a1b2c3d4e5f60718293a4b5c6d7e8f90',
      startedAt: '2026-12-01T22:34:19.000000Z',
    };

    async function render(notExecutedCount: number, reference: typeof REFERENCE | null) {
      TestBed.configureTestingModule({ providers: [provideRouter([])] });
      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', makeTrace());
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      fixture.componentRef.setInput('notExecutedCount', notExecutedCount);
      fixture.componentRef.setInput('notExecutedReference', reference);
      await fixture.whenStable();
      return fixture.nativeElement as HTMLElement;
    }

    it('names the run and links to it when steps were not executed', async () => {
      const page = await render(2, REFERENCE);

      const link = page.querySelector<HTMLAnchorElement>('.flow-details__reference a');
      expect(link?.getAttribute('href')).toBe(`/?trace=${REFERENCE.traceId}`);
      expect(link?.textContent).toContain('a1b2c3d4');
    });

    it('says that the reference was chosen, and offers the way back to the default one', async () => {
      TestBed.configureTestingModule({ providers: [provideRouter([])] });
      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', makeTrace());
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      fixture.componentRef.setInput('notExecutedCount', 1);
      fixture.componentRef.setInput('notExecutedReference', { ...REFERENCE, chosen: true });
      const reset = vi.fn();
      fixture.componentInstance.referenceReset.subscribe(reset);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;

      expect(page.querySelector('.flow-details__reference')?.textContent).toContain('escolheu');
      page.querySelector<HTMLButtonElement>('.flow-details__reference-reset')!.click();

      expect(reset).toHaveBeenCalledTimes(1);
    });

    it('asks for the candidates when the other-reference action is used, and emits the one picked', async () => {
      TestBed.configureTestingModule({ providers: [provideRouter([])] });
      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', makeTrace());
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      fixture.componentRef.setInput('notExecutedCount', 1);
      fixture.componentRef.setInput('notExecutedReference', REFERENCE);
      const requested = vi.fn();
      const chosen = vi.fn();
      fixture.componentInstance.candidatesRequested.subscribe(requested);
      fixture.componentInstance.referenceChosen.subscribe(chosen);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;

      page.querySelector<HTMLButtonElement>('.flow-details__reference-change')!.click();
      fixture.componentRef.setInput('referenceCandidates', [
        { traceId: 'older-1', startedAt: '2026-12-01T20:00:00.000000Z' },
        { traceId: 'older-2', startedAt: '2026-12-01T21:00:00.000000Z' },
      ]);
      await fixture.whenStable();
      const select = page.querySelector<HTMLSelectElement>('.flow-details__reference-select')!;
      select.value = 'older-2';
      select.dispatchEvent(new Event('change'));

      expect(requested).toHaveBeenCalledTimes(1);
      expect(select.options.length).toBe(3);
      expect(chosen).toHaveBeenCalledWith('older-2');
    });

    it('moves the focus to the list when it opens, and back to the action when a run is picked', async () => {
      TestBed.configureTestingModule({ providers: [provideRouter([])] });
      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', makeTrace());
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      fixture.componentRef.setInput('notExecutedCount', 1);
      fixture.componentRef.setInput('notExecutedReference', REFERENCE);
      fixture.componentRef.setInput('referenceCandidates', [
        { traceId: 'older-1', startedAt: '2026-12-01T20:00:00.000000Z' },
      ]);
      await fixture.whenStable();
      const page = fixture.nativeElement as HTMLElement;

      page.querySelector<HTMLButtonElement>('.flow-details__reference-change')!.click();
      await fixture.whenStable();
      const select = page.querySelector<HTMLSelectElement>('.flow-details__reference-select')!;
      expect(document.activeElement).toBe(select);

      select.value = 'older-1';
      select.dispatchEvent(new Event('change'));
      await fixture.whenStable();

      expect(document.activeElement).toBe(page.querySelector('.flow-details__reference-change'));
    });

    it('says nothing when no step was left out', async () => {
      const page = await render(0, REFERENCE);

      expect(page.querySelector('.flow-details__reference')).toBeNull();
    });

    it('says nothing on the first run of a route, which has no reference', async () => {
      const page = await render(2, null);

      expect(page.querySelector('.flow-details__reference')).toBeNull();
    });
  });

  it('shows the request summary and waterfall when nothing is selected', async () => {
    const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
    fixture.componentRef.setInput('trace', makeTrace());
    fixture.componentRef.setInput('slowThresholdMicros', 250_000);
    await fixture.whenStable();

    const text: string = fixture.nativeElement.textContent;
    expect(text).toContain('GET');
    expect(text).toContain('/api/orders/{id}');
    // pt-BR is the default language.
    expect(text).toContain('Etapas');
    expect(fixture.nativeElement.querySelectorAll('.flow-waterfall__row')).toHaveLength(1);
  });

  it('gives each waterfall label the whole component and operation as its tooltip', async () => {
    const trace = makeTrace();
    trace.spans[0].component = 'Minimal API';
    trace.spans[0].operation = 'GET /api/orders/{id:int}/items/{itemId:int}/history';

    const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
    fixture.componentRef.setInput('trace', trace);
    fixture.componentRef.setInput('slowThresholdMicros', 250_000);
    await fixture.whenStable();

    const label: HTMLElement = fixture.nativeElement.querySelector('.flow-waterfall__label');
    expect(label.getAttribute('title')).toBe(
      'Minimal API.GET /api/orders/{id:int}/items/{itemId:int}/history',
    );
  });

  describe('the texts of the panel', () => {
    afterEach(() => {
      localStorage.clear();
    });

    async function render(
      language: 'pt-BR' | 'en',
      trace: FlowTraceDetail,
      selectedSpan: SpanDetail | null = null,
    ) {
      TestBed.inject(LanguageService).setLanguage(language);
      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', trace);
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      fixture.componentRef.setInput('selectedSpan', selectedSpan);
      await fixture.whenStable();
      return fixture;
    }

    it('says "less than 1%" when the share of time no step covers rounds to zero', async () => {
      const trace = makeTrace();
      trace.durationMicros = 402_300;
      trace.spans[0].endedAt = '2026-01-01T00:00:00.401488Z';
      trace.spans[0].durationMicros = 401_488;

      const fixture = await render('en', trace);

      const text: string = fixture.nativeElement.querySelector(
        '.flow-details__unexplained',
      ).textContent;
      expect(text).toContain('<1% of the time');
      expect(text).toContain('812 µs');
      expect(text).not.toContain('0% of the time');
    });

    it('still rounds a share of 1% or more to a whole number', async () => {
      const trace = makeTrace();
      trace.durationMicros = 100_000;
      trace.spans[0].endedAt = '2026-01-01T00:00:00.090000Z';
      trace.spans[0].durationMicros = 90_000;

      const fixture = await render('en', trace);

      expect(
        fixture.nativeElement.querySelector('.flow-details__unexplained').textContent,
      ).toContain('10% of the time');
    });

    it.each([
      ['Success', 'Sucesso', 'Success'],
      ['Error', 'Erro', 'Error'],
      ['Timeout', 'Tempo esgotado', 'Timeout'],
      ['Cancelled', 'Cancelado', 'Cancelled'],
      ['Running', 'Em execução', 'Running'],
    ] as const)(
      'shows the status %s of a step as "%s" in Portuguese and "%s" in English',
      async (status, pt, en) => {
        const detail = makeSpanDetail();
        detail.span.status = status;
        const statusOf = (fixture: { nativeElement: HTMLElement }) => {
          const label = [...fixture.nativeElement.querySelectorAll('dt')].find(
            (dt) => dt.textContent?.trim() === 'Status',
          );
          return label?.nextElementSibling?.textContent?.trim();
        };

        expect(statusOf(await render('pt-BR', makeTrace(), detail))).toBe(pt);
        expect(statusOf(await render('en', makeTrace(), detail))).toBe(en);
      },
    );

    it('names the request summary in the language of the panel', async () => {
      const section = (fixture: { nativeElement: HTMLElement }) =>
        fixture.nativeElement.querySelector('section.flow-details')!.getAttribute('aria-label');

      expect(section(await render('pt-BR', makeTrace()))).toBe('Resumo da requisição');
      expect(section(await render('en', makeTrace()))).toBe('Request summary');
    });

    it('gives the route of the summary a tooltip with the whole route, since the ellipsis cuts it', async () => {
      const trace = makeTrace();
      trace.routeTemplate = '/api/orders/{id:int}/items/{itemId:int}/history/{year:int}';

      const fixture = await render('en', trace);

      expect(
        fixture.nativeElement.querySelector('.flow-details__route').getAttribute('title'),
      ).toBe(trace.routeTemplate);
    });

    it('asks to inspect a step when its row of the waterfall is clicked', async () => {
      const fixture = await render('en', makeTrace());
      const jumped: string[] = [];
      fixture.componentInstance.jumpToSpan.subscribe((spanId) => jumped.push(spanId));

      fixture.nativeElement.querySelector('.flow-waterfall__row button').click();

      expect(jumped).toEqual(['root']);
    });
  });

  describe('unexplained time badge', () => {
    it('shows the badge with the percent and both absolute durations for a finished trace', async () => {
      const trace = makeTrace();
      trace.durationMicros = 100_000;
      trace.spans[0].durationMicros = 60_000;
      trace.spans[0].endedAt = '2026-01-01T00:00:00.060000Z';

      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', trace);
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      await fixture.whenStable();

      const badge: HTMLElement = fixture.nativeElement.querySelector('.flow-details__unexplained');
      expect(badge).not.toBeNull();
      expect(badge.textContent).toContain('40%');
      expect(badge.textContent).toContain('40 ms');
      expect(badge.textContent).toContain('100 ms');
    });

    it('does not show the badge for a trace still running', async () => {
      const trace = makeTrace();
      trace.status = 'Running';
      trace.endedAt = null;
      trace.durationMicros = null;

      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', trace);
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      await fixture.whenStable();

      expect(fixture.nativeElement.querySelector('.flow-details__unexplained')).toBeNull();
    });
  });

  it('shows the full span detail, including children and the delta from the median, when a span is selected', async () => {
    const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
    fixture.componentRef.setInput('trace', makeTrace());
    fixture.componentRef.setInput('slowThresholdMicros', 250_000);
    fixture.componentRef.setInput('selectedSpan', makeSpanDetail());
    await fixture.whenStable();

    const text: string = fixture.nativeElement.textContent;
    expect(text).toContain('OrdersController.Get');
    expect(text).toContain('OrderService.GetAsync');
    expect(text).toContain('+20 ms');
    expect(fixture.nativeElement.querySelectorAll('.flow-waterfall__row')).toHaveLength(0);
  });

  describe('span logs', () => {
    it('shows no logs section when the span has no correlated logs', async () => {
      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', makeTrace());
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      fixture.componentRef.setInput('selectedSpan', makeSpanDetail());
      await fixture.whenStable();

      expect(fixture.nativeElement.querySelector('.flow-details__logs')).toBeNull();
    });

    it('shows level, message and exception for each correlated log', async () => {
      const spanDetail = makeSpanDetail();
      spanDetail.span.logs = [
        {
          timestamp: '2026-01-01T00:00:00.050000Z',
          level: 'Warning',
          message: 'stock running low',
          exceptionType: null,
          exceptionMessage: null,
        },
        {
          timestamp: '2026-01-01T00:00:00.060000Z',
          level: 'Error',
          message: 'order confirmation failed',
          exceptionType: 'System.InvalidOperationException',
          exceptionMessage: 'boom',
        },
      ];

      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', makeTrace());
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      fixture.componentRef.setInput('selectedSpan', spanDetail);
      await fixture.whenStable();

      const entries = fixture.nativeElement.querySelectorAll('.flow-details__log');
      expect(entries).toHaveLength(2);

      const text: string = fixture.nativeElement.textContent;
      expect(text).toContain('stock running low');
      expect(text).toContain('order confirmation failed');
      expect(text).toContain('System.InvalidOperationException');
      expect(text).toContain('boom');
      expect(entries[0].classList.contains('flow-details__log--warning')).toBe(true);
      expect(entries[1].classList.contains('flow-details__log--warning')).toBe(false);
    });
  });

  describe('N+1 group', () => {
    it('shows the N+1 message and jumps to the first sibling when a flagged span is selected', async () => {
      const trace = makeTrace();
      trace.spans.push(dbSpan('q1', 1), dbSpan('q2', 2), dbSpan('q3', 3));

      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', trace);
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      fixture.componentRef.setInput('selectedSpan', makeDbSpanDetail(dbSpan('q2', 2)));
      await fixture.whenStable();

      const text: string = fixture.nativeElement.textContent;
      expect(text).toContain('3');

      let jumpedTo: string | null = null;
      fixture.componentInstance.jumpToSpan.subscribe((spanId) => (jumpedTo = spanId));

      const jumpButton: HTMLButtonElement = fixture.nativeElement.querySelector(
        '.flow-details__warnbox-action',
      );
      jumpButton.click();

      expect(jumpedTo).toBe('q1');
    });

    it('shows no N+1 message when the selected span is not part of a flagged group', async () => {
      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', makeTrace());
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      fixture.componentRef.setInput('selectedSpan', makeSpanDetail());
      await fixture.whenStable();

      expect(fixture.nativeElement.querySelector('.flow-details__warnbox')).toBeNull();
    });
  });

  describe('trace identity (S3)', () => {
    const OWN_ID = 'a'.repeat(32);
    const W3C_ID = 'b'.repeat(32);

    afterEach(() => {
      localStorage.clear();
    });

    async function renderSummary(tags: Record<string, string>, language: 'pt-BR' | 'en') {
      TestBed.inject(LanguageService).setLanguage(language);
      const trace = makeTrace();
      trace.traceId = OWN_ID;
      trace.tags = tags;
      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', trace);
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      await fixture.whenStable();

      const read = (selector: string): string[] =>
        Array.from(fixture.nativeElement.querySelectorAll(selector)).map(
          (element) => (element as HTMLElement).textContent?.trim() ?? '',
        );
      return {
        labels: read('.flow-details__meta-dl dt'),
        values: read('.flow-details__meta-dl dd'),
      };
    }

    it.each(['pt-BR', 'en'] as const)(
      'shows the id of the trace and the W3C trace id, each with its own label, in %s',
      async (language) => {
        const { labels, values } = await renderSummary({ 'w3c.trace_id': W3C_ID }, language);

        expect(labels.slice(0, 2)).toEqual(['Trace', 'W3C trace']);
        expect(values.slice(0, 2)).toEqual([OWN_ID, W3C_ID]);
      },
    );

    it('shows only the id of the trace when the trace has no W3C trace id', async () => {
      const { labels, values } = await renderSummary({}, 'en');

      expect(labels).not.toContain('W3C trace');
      expect(values).not.toContain(W3C_ID);
      expect(values[0]).toBe(OWN_ID);
    });
  });

  describe('a gRPC call, which always answers HTTP 200', () => {
    afterEach(() => {
      localStorage.clear();
    });

    async function renderGrpcCall(
      status: FlowTraceDetail['status'],
      grpcStatusCode: string,
      language: 'pt-BR' | 'en',
    ) {
      TestBed.inject(LanguageService).setLanguage(language);
      const trace = makeTrace();
      trace.status = status;
      trace.tags = { 'rpc.grpc.status_code': grpcStatusCode };
      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', trace);
      fixture.componentRef.setInput('slowThresholdMicros', 250_000);
      await fixture.whenStable();

      const element = fixture.nativeElement as HTMLElement;
      return {
        chips: Array.from(element.querySelectorAll('.flow-details__chip')).map((chip) => ({
          text: chip.textContent?.trim() ?? '',
          danger: chip.classList.contains('flow-details__chip--danger'),
        })),
        note: element.querySelector('.flow-details__grpc-note')?.textContent?.trim() ?? null,
      };
    }

    it.each([
      ['en', 'gRPC answers HTTP 200 even when the call fails.'],
      ['pt-BR', 'O gRPC responde HTTP 200 mesmo quando a chamada falha.'],
    ] as const)(
      'explains a failed call next to its HTTP 200 with the gRPC status, in %s',
      async (language, noteStart) => {
        const { chips, note } = await renderGrpcCall('Error', '13', language);

        expect(chips).toEqual([
          { text: 'HTTP 200', danger: true },
          { text: 'gRPC 13 INTERNAL', danger: true },
        ]);
        expect(note).toContain(noteStart);
      },
    );

    it('shows the gRPC status of a successful call without the note of a failure', async () => {
      const { chips, note } = await renderGrpcCall('Success', '0', 'en');

      expect(chips.map((chip) => chip.text)).toEqual(['HTTP 200', 'gRPC 0 OK']);
      expect(note).toBeNull();
    });
  });

  describe('the explanation of a slow trace', () => {
    afterEach(() => {
      localStorage.clear();
    });

    function stat(operation: string, executionCount: number): ComponentStat {
      return {
        component: 'OrderRepository',
        operation,
        executionCount,
        errorCount: 0,
        medianDurationMicros: 1_000,
        averageDurationMicros: 1_000,
        p95DurationMicros: 3_000,
        maxDurationMicros: 3_000,
      };
    }

    async function render(
      stats: readonly ComponentStat[] | null,
      options: {
        slowThresholdMicros?: number;
        tailSamplingEnabled?: boolean;
        language?: 'pt-BR' | 'en';
      } = {},
    ) {
      TestBed.configureTestingModule({ providers: [provideRouter([])] });
      TestBed.inject(LanguageService).setLanguage(options.language ?? 'en');
      const trace = makeTrace();
      trace.spans = [trace.spans[0], dbSpan('db', 1)];
      const fixture = TestBed.createComponent(FlowDetailsPanelComponent);
      fixture.componentRef.setInput('trace', trace);
      fixture.componentRef.setInput('slowThresholdMicros', options.slowThresholdMicros ?? 50_000);
      fixture.componentRef.setInput('componentStats', stats);
      fixture.componentRef.setInput('tailSamplingEnabled', options.tailSamplingEnabled ?? false);
      await fixture.whenStable();
      return fixture.nativeElement as HTMLElement;
    }

    it('points at the step that went past its usual time, and marks it in the waterfall', async () => {
      const page = await render([stat('SELECT Orders', 30)]);

      expect(page.querySelector('.flow-details__explanation')?.textContent).toContain(
        'OrderRepository.SELECT Orders took 50 ms. Its usual time is 1 ms. This is where the time went.',
      );
      const marked = page.querySelectorAll('.flow-waterfall__row[data-explained]');
      expect(marked).toHaveLength(1);
      expect(marked[0].textContent).toContain('OrderRepository.SELECT Orders');
      expect(marked[0].textContent).toContain('here');
    });

    it('says the same in Portuguese', async () => {
      const page = await render([stat('SELECT Orders', 30)], { language: 'pt-BR' });

      expect(page.querySelector('.flow-details__explanation')?.textContent).toContain(
        'OrderRepository.SELECT Orders levou 50 ms. O normal dela é 1 ms. Foi aqui que o tempo foi.',
      );
    });

    it('says there is no history yet when the step has fewer than 10 runs', async () => {
      const page = await render([
        stat('SELECT Orders', 4),
        { ...stat('Get', 4), component: 'OrdersController' },
      ]);

      expect(page.querySelector('.flow-details__explanation')?.textContent).toContain(
        'There is not enough history to compare this step yet (4 of 10 runs).',
      );
    });

    it('says nothing stood out, and names the step with the most time of its own', async () => {
      const slowAlways = {
        ...stat('SELECT Orders', 30),
        medianDurationMicros: 50_000,
        p95DurationMicros: 60_000,
      };

      const page = await render([slowAlways]);

      expect(page.querySelector('.flow-details__explanation')?.textContent).toContain(
        'No step stood out from its usual time.',
      );
    });

    it('warns that the usual times come from a sample when tail sampling is on', async () => {
      const page = await render([stat('SELECT Orders', 30)], { tailSamplingEnabled: true });

      expect(page.querySelector('.flow-details__explanation-note')?.textContent).toContain(
        'The usual times come from a sample of the traces, because tail sampling is on.',
      );
    });

    it('does not warn about a sample when tail sampling is off', async () => {
      const page = await render([stat('SELECT Orders', 30)]);

      expect(page.querySelector('.flow-details__explanation-note')).toBeNull();
    });

    it('explains nothing for a trace under the slow threshold', async () => {
      const page = await render([stat('SELECT Orders', 30)], { slowThresholdMicros: 250_000 });

      expect(page.querySelector('.flow-details__explanation')).toBeNull();
    });

    it('explains nothing while the statistics have not arrived', async () => {
      const page = await render(null);

      expect(page.querySelector('.flow-details__explanation')).toBeNull();
    });
  });
});
