import { FlowSpan } from '../../core/models';
import { originBehindTheFailure } from './error-origin';

interface Step {
  id: string;
  parent?: string;
  failure?: string;
  origin?: boolean;
  endedAt?: number;
  succeeded?: boolean;
}

function spansOf(steps: Step[]): FlowSpan[] {
  return steps.map((step, sequence) => ({
    spanId: step.id,
    parentSpanId: step.parent ?? null,
    sequence,
    component: step.id,
    operation: 'Run',
    type: 'Service',
    startedAt: '2026-12-28T12:00:00.000Z',
    endedAt: new Date(Date.UTC(2026, 11, 28, 12, 0, 0, step.endedAt ?? 1)).toISOString(),
    durationMicros: 1,
    status: step.succeeded ? 'Success' : 'Error',
    errorType: step.failure ? 'System.InvalidOperationException' : null,
    errorMessage: step.failure ?? null,
    isErrorOrigin: step.origin ?? false,
    tags: {},
    logs: [],
  }));
}

function originOf(steps: Step[]): string | undefined {
  return originBehindTheFailure(spansOf(steps))?.spanId;
}

describe('originBehindTheFailure', () => {
  it('passes over a handled failure and points at the one that brought the request down', () => {
    expect(
      originOf([
        { id: 'route', failure: 'repo' },
        { id: 'service', parent: 'route', failure: 'repo' },
        { id: 'cache', parent: 'service', failure: 'cache', origin: true },
        { id: 'repo', parent: 'service', failure: 'repo', origin: true },
      ]),
    ).toBe('repo');
  });

  it('points at the failure when the route handled it and answered a 500 without an exception', () => {
    expect(
      originOf([
        { id: 'route', origin: true },
        { id: 'service', parent: 'route', failure: 'repo' },
        { id: 'repo', parent: 'service', failure: 'repo', origin: true },
      ]),
    ).toBe('repo');
  });

  it('takes the last to end among the steps that threw the same exception', () => {
    expect(
      originOf([
        { id: 'route', origin: true },
        { id: 'service', parent: 'route', failure: 'repo', endedAt: 3 },
        { id: 'repo', parent: 'service', failure: 'repo', origin: true, endedAt: 1 },
        { id: 'fallback', parent: 'service', failure: 'repo', origin: true, endedAt: 2 },
      ]),
    ).toBe('fallback');
  });

  it('goes to the last origin to end below a wrapper no origin carries', () => {
    expect(
      originOf([
        { id: 'route', failure: 'both' },
        { id: 'service', parent: 'route', failure: 'both' },
        { id: 'a', parent: 'service', failure: 'a', origin: true, endedAt: 1 },
        { id: 'b', parent: 'service', failure: 'b', origin: true, endedAt: 2 },
      ]),
    ).toBe('b');
  });

  it('points at the first to finish of a WhenAll, whose exception the steps above carry', () => {
    expect(
      originOf([
        { id: 'route', failure: 'b' },
        { id: 'a', parent: 'route', failure: 'a', origin: true, endedAt: 2 },
        { id: 'b', parent: 'route', failure: 'b', origin: true, endedAt: 1 },
      ]),
    ).toBe('b');
  });

  it('keeps the banner of a trace recorded before with two origins for a wrapped exception', () => {
    expect(
      originOf([
        { id: 'route', failure: 'wrapper' },
        { id: 'service', parent: 'route', failure: 'wrapper', origin: true },
        { id: 'repo', parent: 'service', failure: 'repo', origin: true },
      ]),
    ).toBe('service');
  });

  it('keeps the route when it failed with no failure below it', () => {
    expect(originOf([{ id: 'route', origin: true }])).toBe('route');
  });

  it('has no origin when no step is marked as one', () => {
    expect(originOf([{ id: 'route', failure: 'x' }])).toBeUndefined();
  });
});
