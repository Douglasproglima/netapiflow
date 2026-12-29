import {
  buildGraph,
  findNPlusOneGroup,
  GraphBuilderInput,
  N_PLUS_ONE_THRESHOLD,
} from './graph-builder';
import { ComponentType, FlowSpan, FlowStatus } from '../../../core/models';
import { STATE_LINE_SEPARATOR, StepTextWidth, estimatedStepTextWidth } from './step-text';

const SLOW_THRESHOLD_MICROS = 250_000;

function span(
  overrides: Partial<FlowSpan> &
    Pick<FlowSpan, 'spanId' | 'parentSpanId' | 'sequence' | 'component' | 'operation'>,
): FlowSpan {
  return {
    type: 'Service' as ComponentType,
    startedAt: '2026-01-01T00:00:00.000000Z',
    endedAt: '2026-01-01T00:00:00.100000Z',
    durationMicros: 100_000,
    status: 'Success' as FlowStatus,
    errorType: null,
    errorMessage: null,
    isErrorOrigin: false,
    tags: {},
    logs: [],
    ...overrides,
  };
}

function input(
  overrides: Partial<GraphBuilderInput> & Pick<GraphBuilderInput, 'spans'>,
): GraphBuilderInput {
  return {
    traceStatus: 'Success',
    slowThresholdMicros: SLOW_THRESHOLD_MICROS,
    stepTextWidth: estimatedStepTextWidth,
    ...overrides,
  };
}

describe('buildGraph', () => {
  describe('makes a node wide enough for the longest state name beside its component type', () => {
    const stateLineStartPx = 63;
    const rightMarginPx = 10;
    const measuredStateLinePx = 190;

    function widthOfARepositoryStep(stepTextWidth: StepTextWidth): number {
      return buildGraph(
        input({
          spans: [
            span({
              spanId: 'root',
              parentSpanId: null,
              sequence: 0,
              component: 'C',
              operation: 'Op',
              type: 'Repository' as ComponentType,
            }),
          ],
          stepTextWidth,
        }),
      ).nodes[0].width;
    }

    function measuring(stateLine: string): StepTextWidth {
      return (text, role) =>
        text === stateLine ? measuredStateLinePx : estimatedStepTextWidth(text, role);
    }

    it('in Portuguese, as in Não executado · Repository', () => {
      expect(
        widthOfARepositoryStep(measuring(`Não executado${STATE_LINE_SEPARATOR}Repository`)),
      ).toBeGreaterThanOrEqual(stateLineStartPx + measuredStateLinePx + rightMarginPx);
    });

    it('in English, as in Completed · Repository', () => {
      expect(
        widthOfARepositoryStep(measuring(`Completed${STATE_LINE_SEPARATOR}Repository`)),
      ).toBeGreaterThanOrEqual(stateLineStartPx + measuredStateLinePx + rightMarginPx);
    });
  });

  it('makes a node wide enough for the measured operation and its duration', () => {
    const operationStartPx = 48;
    const gapPx = 8;
    const rightMarginPx = 10;
    const stepTextWidth: StepTextWidth = (text, role) =>
      role === 'operation' ? 150 : role === 'duration' ? 60 : estimatedStepTextWidth(text, role);

    const [node] = buildGraph(
      input({
        spans: [
          span({
            spanId: 'root',
            parentSpanId: null,
            sequence: 0,
            component: 'C',
            operation: 'GetShippingStatus',
          }),
        ],
        stepTextWidth,
      }),
    ).nodes;

    expect(node.width).toBeGreaterThanOrEqual(operationStartPx + 150 + gapPx + 60 + rightMarginPx);
  });

  it('returns an empty graph when there are no spans and no blueprint', () => {
    const result = buildGraph(input({ spans: [] }));

    expect(result.nodes).toEqual([]);
    expect(result.edges).toEqual([]);
  });

  it('shows a span the client aborted as cancelled, and an error span as error even beside it', () => {
    const result = buildGraph(
      input({
        spans: [
          span({
            spanId: 'root',
            parentSpanId: null,
            sequence: 0,
            component: 'C',
            operation: 'Root',
            status: 'Cancelled',
          }),
          span({
            spanId: 'a',
            parentSpanId: 'root',
            sequence: 1,
            component: 'C',
            operation: 'A',
            status: 'Cancelled',
          }),
          span({
            spanId: 'b',
            parentSpanId: 'root',
            sequence: 2,
            component: 'C',
            operation: 'B',
            status: 'Error',
          }),
        ],
      }),
    );

    expect(result.nodes.map((node) => node.state)).toEqual(['cancelled', 'cancelled', 'error']);
  });

  it('lays out a 3-level hierarchy with one node per span and one edge per parent/child pair', () => {
    const spans: FlowSpan[] = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
      }),
      span({
        spanId: 'mid',
        parentSpanId: 'root',
        sequence: 1,
        component: 'OrderService',
        operation: 'GetAsync',
      }),
      span({
        spanId: 'leaf',
        parentSpanId: 'mid',
        sequence: 2,
        component: 'OrderRepository',
        operation: 'FindAsync',
      }),
    ];

    const result = buildGraph(input({ spans }));

    expect(result.nodes.map((n) => n.id).sort()).toEqual(['leaf', 'mid', 'root']);
    expect(result.edges).toHaveLength(2);
    expect(result.edges).toContainEqual(
      expect.objectContaining({ sourceId: 'root', targetId: 'mid' }),
    );
    expect(result.edges).toContainEqual(
      expect.objectContaining({ sourceId: 'mid', targetId: 'leaf' }),
    );

    const byId = Object.fromEntries(result.nodes.map((n) => [n.id, n]));
    // Left-to-right layout (guide seção 6.4): each level strictly to the right of the previous one.
    expect(byId['mid'].x).toBeGreaterThan(byId['root'].x);
    expect(byId['leaf'].x).toBeGreaterThan(byId['mid'].x);
    expect(byId['root'].sequence).toBe(0);
    expect(byId['mid'].sequence).toBe(1);
    expect(byId['leaf'].sequence).toBe(2);
  });

  it('lays out top-to-bottom instead of left-to-right when rankdir is TB', () => {
    const spans: FlowSpan[] = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
      }),
      span({
        spanId: 'mid',
        parentSpanId: 'root',
        sequence: 1,
        component: 'OrderService',
        operation: 'GetAsync',
      }),
      span({
        spanId: 'leaf',
        parentSpanId: 'mid',
        sequence: 2,
        component: 'OrderRepository',
        operation: 'FindAsync',
      }),
    ];

    const resultTb = buildGraph(input({ spans, rankdir: 'TB' }));
    const resultLr = buildGraph(input({ spans, rankdir: 'LR' }));

    const byIdTb = Object.fromEntries(resultTb.nodes.map((n) => [n.id, n]));
    const byIdLr = Object.fromEntries(resultLr.nodes.map((n) => [n.id, n]));

    // Top-to-bottom: each level strictly below the previous one, same as the LR case asserts
    // strictly to the right (above) — the opposite axis carries the rank order instead.
    expect(byIdTb['mid'].y).toBeGreaterThan(byIdTb['root'].y);
    expect(byIdTb['leaf'].y).toBeGreaterThan(byIdTb['mid'].y);

    // The default ('LR', asserted above) spreads ranks across x; swapping to 'TB' collapses that
    // spread onto y instead, so the resulting layout is never identical to the default's.
    expect(resultTb).not.toEqual(resultLr);
    expect(byIdTb['leaf'].x).not.toBe(byIdLr['leaf'].x);
  });

  it('finds the root even when its parentSpanId is a dangling, non-null ambient id', () => {
    // Real data shape: the root span's parentSpanId points at ASP.NET Core's own Activity, which
    // is never one of NetApiFlow's own spans — not `null` as the earlier synthetic fixtures above
    // always assumed.
    const spans: FlowSpan[] = [
      span({
        spanId: 'root',
        parentSpanId: '55aa63b602cd359e',
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
      }),
      span({
        spanId: 'mid',
        parentSpanId: 'root',
        sequence: 1,
        component: 'OrderService',
        operation: 'GetAsync',
      }),
    ];

    const result = buildGraph(input({ spans }));

    expect(result.nodes.map((n) => n.id).sort()).toEqual(['mid', 'root']);
    expect(result.edges).toContainEqual(
      expect.objectContaining({ sourceId: 'root', targetId: 'mid' }),
    );
  });

  it('marks a successful span under the slow threshold as completed', () => {
    const spans = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Op',
        durationMicros: 1000,
        status: 'Success',
      }),
    ];

    const result = buildGraph(input({ spans }));

    expect(result.nodes[0].state).toBe('completed');
  });

  it('marks a successful span at or above the slow threshold as slow', () => {
    const spans = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Op',
        durationMicros: SLOW_THRESHOLD_MICROS,
        status: 'Success',
      }),
    ];

    const result = buildGraph(input({ spans }));

    expect(result.nodes[0].state).toBe('slow');
  });

  it('marks an errored span as error', () => {
    const spans = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Op',
        status: 'Error',
      }),
    ];

    const result = buildGraph(input({ spans }));

    expect(result.nodes[0].state).toBe('error');
  });

  it('marks a still-running span as running', () => {
    const spans = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Op',
        status: 'Running',
        endedAt: null,
        durationMicros: null,
      }),
    ];

    const result = buildGraph(input({ spans, traceStatus: 'Running' }));

    expect(result.nodes[0].state).toBe('running');
  });

  it('infers a not-executed step from the blueprint once the trace has concluded', () => {
    const spans = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
      }),
    ];
    const blueprintSpans = [
      span({
        spanId: 'bp-root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
      }),
      span({
        spanId: 'bp-cache-miss',
        parentSpanId: 'bp-root',
        sequence: 1,
        component: 'CacheMissHandler',
        operation: 'Reload',
      }),
    ];

    const result = buildGraph(input({ spans, traceStatus: 'Success', blueprintSpans }));

    const ghost = result.nodes.find((n) => n.component === 'CacheMissHandler');
    expect(ghost).toBeDefined();
    expect(ghost?.state).toBe('not-executed');
    expect(ghost?.sequence).toBeNull();
    expect(result.edges).toContainEqual(
      expect.objectContaining({ sourceId: 'root', targetId: ghost?.id }),
    );
  });

  it('infers a waiting step from the blueprint while the trace is still running', () => {
    const spans = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
        status: 'Running',
        endedAt: null,
        durationMicros: null,
      }),
    ];
    const blueprintSpans = [
      span({
        spanId: 'bp-root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
      }),
      span({
        spanId: 'bp-service',
        parentSpanId: 'bp-root',
        sequence: 1,
        component: 'OrderService',
        operation: 'GetAsync',
      }),
    ];

    const result = buildGraph(input({ spans, traceStatus: 'Running', blueprintSpans }));

    const ghost = result.nodes.find((n) => n.component === 'OrderService');
    expect(ghost?.state).toBe('waiting');
  });

  it('marks a span the replay has not revealed yet as waiting, not not-executed, even on a concluded trace (A4)', () => {
    // The replay call site passes only the steps revealed so far as `spans`, and the full
    // concluded trace as `fullSpans` (flow-page.component.ts). `traceStatus` is the already-final
    // status — `inProgress` is the only signal that distinguishes "replay still has more to
    // reveal" from "this branch truly never ran".
    const revealedSoFar = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
      }),
    ];
    const fullTrace = [
      ...revealedSoFar,
      span({
        spanId: 'service',
        parentSpanId: 'root',
        sequence: 1,
        component: 'OrderService',
        operation: 'GetAsync',
      }),
    ];

    const stillReplaying = buildGraph(
      input({
        spans: revealedSoFar,
        traceStatus: 'Success',
        fullSpans: fullTrace,
        inProgress: true,
      }),
    );
    expect(stillReplaying.nodes.find((n) => n.component === 'OrderService')?.state).toBe('waiting');

    const replayFinished = buildGraph(
      input({
        spans: revealedSoFar,
        traceStatus: 'Success',
        fullSpans: fullTrace,
        inProgress: false,
      }),
    );
    expect(replayFinished.nodes.find((n) => n.component === 'OrderService')?.state).toBe(
      'not-executed',
    );
  });

  it('replaying an errored trace that also has a blueprint: own not-yet-revealed span waits, blueprint-only ghost is not-executed from the start (M1)', () => {
    // This execution's own complete record: root succeeded, then failed before reaching the
    // step the blueprint (a past successful run) shows coming next.
    const fullTrace = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Confirm',
      }),
      span({
        spanId: 'rule',
        parentSpanId: 'root',
        sequence: 1,
        component: 'OrderService',
        operation: 'ValidateBusinessRule',
        status: 'Error',
        errorType: 'BusinessRuleException',
      }),
    ];
    const blueprintSpans = [
      ...fullTrace.map((s) => ({ ...s, status: 'Success' as FlowStatus })),
      span({
        spanId: 'bp-repo',
        parentSpanId: 'rule',
        sequence: 2,
        component: 'OrderRepository',
        operation: 'SaveAsync',
      }),
    ];

    // Replay step 0: nothing of this execution revealed yet.
    const result = buildGraph(
      input({
        spans: [],
        traceStatus: 'Error',
        fullSpans: fullTrace,
        blueprintSpans,
        inProgress: true,
      }),
    );

    // `rule` belongs to this execution's own fullSpans, just not revealed yet: waiting.
    expect(result.nodes.find((n) => n.component === 'OrderService')?.state).toBe('waiting');
    // `bp-repo` never happened in fullSpans at all (the rule failed first): not-executed
    // immediately, even though the replay is still in progress and `rule` itself is still
    // presented as unrevealed.
    expect(result.nodes.find((n) => n.component === 'OrderRepository')?.state).toBe('not-executed');

    // Once the replay finishes, `rule` flips too; the blueprint-only ghost was already settled.
    const finished = buildGraph(
      input({
        spans: fullTrace,
        traceStatus: 'Error',
        fullSpans: fullTrace,
        blueprintSpans,
        inProgress: false,
      }),
    );
    expect(finished.nodes.find((n) => n.component === 'OrderService')?.state).toBe('error');
    expect(finished.nodes.find((n) => n.component === 'OrderRepository')?.state).toBe(
      'not-executed',
    );
  });

  it('does not ghost a blueprint step that did execute, even if the real span has a different id', () => {
    const spans = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
      }),
      span({
        spanId: 'real-service',
        parentSpanId: 'root',
        sequence: 1,
        component: 'OrderService',
        operation: 'GetAsync',
      }),
    ];
    const blueprintSpans = [
      span({
        spanId: 'bp-root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
      }),
      span({
        spanId: 'bp-service',
        parentSpanId: 'bp-root',
        sequence: 1,
        component: 'OrderService',
        operation: 'GetAsync',
      }),
    ];

    const result = buildGraph(input({ spans, blueprintSpans }));

    expect(result.nodes).toHaveLength(2);
    expect(result.nodes.some((n) => n.state === 'not-executed' || n.state === 'waiting')).toBe(
      false,
    );
  });

  it('keeps real siblings untouched when only one blueprint branch is missing', () => {
    const spans = [
      span({
        spanId: 'root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
      }),
      span({
        spanId: 'taken-branch',
        parentSpanId: 'root',
        sequence: 1,
        component: 'CacheHitHandler',
        operation: 'Serve',
      }),
    ];
    const blueprintSpans = [
      span({
        spanId: 'bp-root',
        parentSpanId: null,
        sequence: 0,
        component: 'OrdersController',
        operation: 'Get',
      }),
      span({
        spanId: 'bp-taken',
        parentSpanId: 'bp-root',
        sequence: 1,
        component: 'CacheHitHandler',
        operation: 'Serve',
      }),
      span({
        spanId: 'bp-missed',
        parentSpanId: 'bp-root',
        sequence: 2,
        component: 'CacheMissHandler',
        operation: 'Reload',
      }),
    ];

    const result = buildGraph(input({ spans, blueprintSpans }));

    expect(result.nodes).toHaveLength(3);
    const takenBranch = result.nodes.find((n) => n.component === 'CacheHitHandler');
    expect(takenBranch?.state).toBe('completed');
    const missedBranch = result.nodes.find((n) => n.component === 'CacheMissHandler');
    expect(missedBranch?.state).toBe('not-executed');
  });

  describe('N+1 detection', () => {
    it('marks every member of a (component, operation) group spread under different parents once it reaches the threshold', () => {
      const spans: FlowSpan[] = [
        span({
          spanId: 'root',
          parentSpanId: null,
          sequence: 0,
          component: 'OrdersController',
          operation: 'Get',
        }),
        span({
          spanId: 'loop-1',
          parentSpanId: 'root',
          sequence: 1,
          component: 'OrderService',
          operation: 'GetAsync',
        }),
        span({
          spanId: 'query-1',
          parentSpanId: 'loop-1',
          sequence: 2,
          component: 'OrderRepository',
          operation: 'SELECT Orders',
          type: 'Database' as ComponentType,
        }),
        span({
          spanId: 'loop-2',
          parentSpanId: 'root',
          sequence: 3,
          component: 'OrderService',
          operation: 'GetAsync',
        }),
        span({
          spanId: 'query-2',
          parentSpanId: 'loop-2',
          sequence: 4,
          component: 'OrderRepository',
          operation: 'SELECT Orders',
          type: 'Database' as ComponentType,
        }),
        span({
          spanId: 'loop-3',
          parentSpanId: 'root',
          sequence: 5,
          component: 'OrderService',
          operation: 'GetAsync',
        }),
        span({
          spanId: 'query-3',
          parentSpanId: 'loop-3',
          sequence: 6,
          component: 'OrderRepository',
          operation: 'SELECT Orders',
          type: 'Database' as ComponentType,
        }),
      ];

      const result = buildGraph(input({ spans }));

      const queryNodes = result.nodes.filter((n) => n.id.startsWith('query-'));
      expect(queryNodes).toHaveLength(3);
      for (const node of queryNodes) {
        expect(node.nPlusOneCount).toBe(3);
      }
    });

    it('does not mark a group below the threshold', () => {
      const spans: FlowSpan[] = [
        span({
          spanId: 'root',
          parentSpanId: null,
          sequence: 0,
          component: 'C',
          operation: 'Op',
        }),
        span({
          spanId: 'query-1',
          parentSpanId: 'root',
          sequence: 1,
          component: 'OrderRepository',
          operation: 'SELECT Orders',
          type: 'Database' as ComponentType,
        }),
        span({
          spanId: 'query-2',
          parentSpanId: 'root',
          sequence: 2,
          component: 'OrderRepository',
          operation: 'SELECT Orders',
          type: 'Database' as ComponentType,
        }),
      ];

      const result = buildGraph(input({ spans }));

      expect(result.nodes.find((n) => n.id === 'query-1')?.nPlusOneCount).toBeNull();
      expect(result.nodes.find((n) => n.id === 'query-2')?.nPlusOneCount).toBeNull();
    });

    it('never groups Database spans with a different operation, even at threshold count', () => {
      const spans: FlowSpan[] = [
        span({
          spanId: 'root',
          parentSpanId: null,
          sequence: 0,
          component: 'C',
          operation: 'Op',
        }),
        span({
          spanId: 'query-orders',
          parentSpanId: 'root',
          sequence: 1,
          component: 'OrderRepository',
          operation: 'SELECT Orders',
          type: 'Database' as ComponentType,
        }),
        span({
          spanId: 'query-items-1',
          parentSpanId: 'root',
          sequence: 2,
          component: 'OrderRepository',
          operation: 'SELECT Items',
          type: 'Database' as ComponentType,
        }),
        span({
          spanId: 'query-items-2',
          parentSpanId: 'root',
          sequence: 3,
          component: 'OrderRepository',
          operation: 'SELECT Items',
          type: 'Database' as ComponentType,
        }),
      ];

      const result = buildGraph(input({ spans }));

      expect(result.nodes.find((n) => n.id === 'query-orders')?.nPlusOneCount).toBeNull();
      expect(result.nodes.find((n) => n.id === 'query-items-1')?.nPlusOneCount).toBeNull();
    });

    it('never counts or marks a ghost node, even when its blueprint shape matches a real N+1 group', () => {
      const spans: FlowSpan[] = [
        span({
          spanId: 'root',
          parentSpanId: null,
          sequence: 0,
          component: 'C',
          operation: 'Op',
        }),
        span({
          spanId: 'query-1',
          parentSpanId: 'root',
          sequence: 1,
          component: 'OrderRepository',
          operation: 'SELECT Orders',
          type: 'Database' as ComponentType,
        }),
        span({
          spanId: 'query-2',
          parentSpanId: 'root',
          sequence: 2,
          component: 'OrderRepository',
          operation: 'SELECT Orders',
          type: 'Database' as ComponentType,
        }),
      ];
      const blueprintSpans: FlowSpan[] = [
        ...spans,
        span({
          spanId: 'bp-query-3',
          parentSpanId: 'root',
          sequence: 3,
          component: 'OrderRepository',
          operation: 'SELECT Orders',
          type: 'Database' as ComponentType,
        }),
      ];

      const result = buildGraph(input({ spans, blueprintSpans }));

      const ghost = result.nodes.find(
        (n) => n.component === 'OrderRepository' && n.sequence === null,
      );
      expect(ghost).toBeDefined();
      expect(ghost?.nPlusOneCount).toBeNull();
      expect(result.nodes.find((n) => n.id === 'query-1')?.nPlusOneCount).toBeNull();
      expect(result.nodes.find((n) => n.id === 'query-2')?.nPlusOneCount).toBeNull();
    });
  });
});

describe('findNPlusOneGroup', () => {
  function dbSpan(spanId: string, sequence: number, operation = 'SELECT Orders'): FlowSpan {
    return span({
      spanId,
      parentSpanId: null,
      sequence,
      component: 'OrderRepository',
      operation,
      type: 'Database' as ComponentType,
    });
  }

  it('returns the whole group, sorted by sequence, once the threshold is reached', () => {
    const spans = [dbSpan('c', 2), dbSpan('a', 0), dbSpan('b', 1)];

    const group = findNPlusOneGroup(spans, 'b');

    expect(group.map((s) => s.spanId)).toEqual(['a', 'b', 'c']);
    expect(group.length).toBeGreaterThanOrEqual(N_PLUS_ONE_THRESHOLD);
  });

  it('returns an empty array when the group is below the threshold', () => {
    const spans = [dbSpan('a', 0), dbSpan('b', 1)];

    expect(findNPlusOneGroup(spans, 'a')).toEqual([]);
  });

  it('returns an empty array for a span that is not of type Database', () => {
    const spans = [
      span({ spanId: 'svc', parentSpanId: null, sequence: 0, component: 'C', operation: 'Op' }),
    ];

    expect(findNPlusOneGroup(spans, 'svc')).toEqual([]);
  });
});
