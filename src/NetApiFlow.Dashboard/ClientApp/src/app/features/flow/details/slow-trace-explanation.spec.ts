import { describe, expect, it } from 'vitest';
import { ComponentStat, FlowSpan } from '../../../core/models';
import { explainSlowTrace } from './slow-trace-explanation';

function step(
  spanId: string,
  parentSpanId: string | null,
  operation: string,
  durationMs: number,
): FlowSpan {
  return {
    spanId,
    parentSpanId,
    sequence: 0,
    component: 'Svc',
    operation,
    type: 'Service',
    startedAt: '2026-01-01T00:00:00.000000Z',
    endedAt: '2026-01-01T00:00:01.000000Z',
    durationMicros: durationMs * 1000,
    status: 'Success',
    errorType: null,
    errorMessage: null,
    isErrorOrigin: false,
    tags: {},
    logs: [],
  };
}

function usually(
  operation: string,
  medianMs: number,
  p95Ms: number,
  executionCount = 50,
): ComponentStat {
  return {
    component: 'Svc',
    operation,
    executionCount,
    errorCount: 0,
    medianDurationMicros: medianMs * 1000,
    averageDurationMicros: medianMs * 1000,
    p95DurationMicros: p95Ms * 1000,
    maxDurationMicros: p95Ms * 1000,
  };
}

describe('explainSlowTrace', () => {
  it('points at the one step that went past its usual time', () => {
    const spans = [step('a', null, 'Handle', 400), step('b', 'a', 'Query', 380)];
    const stats = [usually('Handle', 40, 80), usually('Query', 10, 30)];

    expect(explainSlowTrace(spans, stats)).toEqual({
      kind: 'pointed',
      spanId: 'b',
      label: 'Svc.Query',
      durationMicros: 380_000,
      medianMicros: 10_000,
    });
  });

  it('points at the marked step with the most time of its own, not at its marked parent', () => {
    const spans = [
      step('root', null, 'Endpoint', 717),
      step('handler', 'root', 'Handle', 716),
      step('service', 'handler', 'Get', 715),
      step('repository', 'service', 'Find', 377),
    ];
    const stats = [
      usually('Endpoint', 20, 60),
      usually('Handle', 19, 58),
      usually('Get', 18, 55),
      usually('Find', 1, 3),
    ];

    const explanation = explainSlowTrace(spans, stats);

    expect(explanation?.kind).toBe('pointed');
    expect(explanation?.spanId).toBe('repository');
  });

  it('points at a parent whose own time is the delay, outside any child', () => {
    const spans = [step('root', null, 'Handle', 143), step('child', 'root', 'Query', 10)];
    const stats = [usually('Handle', 5, 20), usually('Query', 2, 8)];

    expect(explainSlowTrace(spans, stats)?.spanId).toBe('root');
  });

  it('treats the negative own time of a parent with parallel children as zero', () => {
    const spans = [
      step('root', null, 'Handle', 100),
      step('left', 'root', 'Left', 90),
      step('right', 'root', 'Right', 90),
    ];
    const stats = [usually('Handle', 10, 20), usually('Left', 10, 20), usually('Right', 10, 20)];

    const explanation = explainSlowTrace(spans, stats);

    expect(explanation?.kind).toBe('pointed');
    expect(explanation?.spanId).not.toBe('root');
  });

  it('marks a step that equals its p95 when the history is short', () => {
    const spans = [step('a', null, 'Handle', 300)];
    const stats = [usually('Handle', 40, 300, 10)];

    expect(explainSlowTrace(spans, stats)?.kind).toBe('pointed');
  });

  it('does not mark a step less than 5 ms above its median', () => {
    const spans = [step('a', null, 'Handle', 4)];
    const stats = [usually('Handle', 0.5, 1)];

    expect(explainSlowTrace(spans, stats)?.kind).toBe('nothingStoodOut');
  });

  it('does not mark a step under three times its median', () => {
    const spans = [step('a', null, 'Handle', 290)];
    const stats = [usually('Handle', 100, 200)];

    expect(explainSlowTrace(spans, stats)?.kind).toBe('nothingStoodOut');
  });

  it('says nothing stood out and names the step with the most time of its own', () => {
    const spans = [step('a', null, 'Handle', 300), step('b', 'a', 'Wait', 280)];
    const stats = [usually('Handle', 300, 320), usually('Wait', 280, 300)];

    expect(explainSlowTrace(spans, stats)).toEqual({
      kind: 'nothingStoodOut',
      spanId: 'b',
      label: 'Svc.Wait',
      ownTimeMicros: 280_000,
    });
  });

  it('says there is no history when no step has the minimum of runs', () => {
    const spans = [step('a', null, 'Handle', 300)];
    const stats = [usually('Handle', 40, 80, 9)];

    expect(explainSlowTrace(spans, stats)).toEqual({
      kind: 'noHistory',
      spanId: 'a',
      label: 'Svc.Handle',
      runs: 9,
    });
  });

  it('says there is no history, with zero runs, for a step the statistics do not know', () => {
    const spans = [step('a', null, 'Handle', 300)];

    expect(explainSlowTrace(spans, [])).toEqual({
      kind: 'noHistory',
      spanId: 'a',
      label: 'Svc.Handle',
      runs: 0,
    });
  });

  it('explains nothing for a trace without a finished step', () => {
    const open = { ...step('a', null, 'Handle', 1), durationMicros: null };

    expect(explainSlowTrace([open], [])).toBeNull();
  });
});
