import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { vi } from 'vitest';
import { ApiService } from './api.service';
import { LiveTracesService } from './live-traces.service';
import { FlowEvent, FlowTraceSummary } from './models';
import { SseService } from './sse.service';

describe('LiveTracesService', () => {
  const events = new Subject<FlowEvent>();
  const answers: Subject<FlowTraceSummary[]>[] = [];
  const getLiveTraces = vi.fn(() => {
    const answer = new Subject<FlowTraceSummary[]>();
    answers.push(answer);
    return answer;
  });
  const traces = (...ids: string[]) => ids.map((traceId) => ({ traceId }) as FlowTraceSummary);
  const discard = (traceId: string) =>
    events.next({ eventId: 1, type: 'TraceDiscarded', traceId, timestamp: '2026-01-01T00:00:00Z' });

  function watchTheLiveList(): string[][] {
    answers.length = 0;
    getLiveTraces.mockClear();
    TestBed.configureTestingModule({
      providers: [
        { provide: ApiService, useValue: { getLiveTraces } },
        {
          provide: SseService,
          useValue: { events$: events.asObservable(), reconnected$: new Subject<void>() },
        },
      ],
    });
    const lists: string[][] = [];
    TestBed.inject(LiveTracesService)
      .watch()
      .subscribe((list) => lists.push(list!.map((trace) => trace.traceId)));
    return lists;
  }

  it('takes a discarded trace out of the live list without asking the server again', () => {
    const lists = watchTheLiveList();
    answers[0].next(traces('kept', 'excluded'));

    discard('excluded');

    expect(lists).toEqual([['kept', 'excluded'], ['kept']]);
    expect(getLiveTraces).toHaveBeenCalledTimes(1);
  });

  it('keeps a discarded trace out of an answer that was already on its way', () => {
    const lists = watchTheLiveList();

    discard('excluded');
    answers[0].next(traces('kept', 'excluded'));

    expect(lists.at(-1)).toEqual(['kept']);
  });
});
