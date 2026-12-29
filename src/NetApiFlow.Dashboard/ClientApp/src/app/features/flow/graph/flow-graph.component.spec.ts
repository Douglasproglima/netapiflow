import { TestBed } from '@angular/core/testing';
import { FlowGraphComponent } from './flow-graph.component';
import { buildGraph } from './graph-builder';
import { estimatedStepTextWidth } from './step-text';
import { ComponentType, FlowSpan, FlowStatus } from '../../../core/models';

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

describe('FlowGraphComponent', () => {
  it('renders one SVG group per node and one path per edge, each with the right start order', async () => {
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
    const { nodes, edges } = buildGraph({
      spans,
      traceStatus: 'Success',
      slowThresholdMicros: 250_000,
      stepTextWidth: estimatedStepTextWidth,
    });

    const fixture = TestBed.createComponent(FlowGraphComponent);
    fixture.componentRef.setInput('nodes', nodes);
    fixture.componentRef.setInput('edges', edges);
    await fixture.whenStable();

    const nodeElements = fixture.nativeElement.querySelectorAll('.flow-graph__node');
    const edgeElements = fixture.nativeElement.querySelectorAll('.flow-graph__edge');

    expect(nodeElements.length).toBe(3);
    expect(edgeElements.length).toBe(2);

    // The sequence pill renders on the incoming edge, not inside the node (guide seção 6.4) — the
    // root has no incoming edge, so only the two non-root nodes get a pill.
    const edgeSequenceElements = fixture.nativeElement.querySelectorAll(
      '.flow-graph__edge-sequence text',
    );
    const sequenceTexts = Array.from(edgeSequenceElements).map((el) => (el as Element).textContent);

    expect(sequenceTexts).toEqual(['#1', '#2']);
  });

  it('emits nodeSelected with the clicked node id', async () => {
    const spans: FlowSpan[] = [
      span({ spanId: 'root', parentSpanId: null, sequence: 0, component: 'C', operation: 'Op' }),
    ];
    const { nodes, edges } = buildGraph({
      spans,
      traceStatus: 'Success',
      slowThresholdMicros: 250_000,
      stepTextWidth: estimatedStepTextWidth,
    });

    const fixture = TestBed.createComponent(FlowGraphComponent);
    fixture.componentRef.setInput('nodes', nodes);
    fixture.componentRef.setInput('edges', edges);
    await fixture.whenStable();

    let selectedId: string | null = null;
    fixture.componentInstance.nodeSelected.subscribe((id) => (selectedId = id));

    const nodeElement: HTMLElement = fixture.nativeElement.querySelector('.flow-graph__node');
    nodeElement.dispatchEvent(new MouseEvent('click', { bubbles: true }));

    expect(selectedId).toBe('root');
  });

  it('emits nodeSelected on Space, same as Enter', async () => {
    const spans: FlowSpan[] = [
      span({ spanId: 'root', parentSpanId: null, sequence: 0, component: 'C', operation: 'Op' }),
    ];
    const { nodes, edges } = buildGraph({
      spans,
      traceStatus: 'Success',
      slowThresholdMicros: 250_000,
      stepTextWidth: estimatedStepTextWidth,
    });

    const fixture = TestBed.createComponent(FlowGraphComponent);
    fixture.componentRef.setInput('nodes', nodes);
    fixture.componentRef.setInput('edges', edges);
    await fixture.whenStable();

    let selectedId: string | null = null;
    fixture.componentInstance.nodeSelected.subscribe((id) => (selectedId = id));

    const nodeElement: HTMLElement = fixture.nativeElement.querySelector('.flow-graph__node');
    nodeElement.dispatchEvent(
      new KeyboardEvent('keydown', { key: ' ', code: 'Space', bubbles: true, cancelable: true }),
    );

    expect(selectedId).toBe('root');
  });

  it('reflects the selected node with aria-pressed="true", and the rest with "false"', async () => {
    const spans: FlowSpan[] = [
      span({ spanId: 'root', parentSpanId: null, sequence: 0, component: 'C', operation: 'Op' }),
      span({
        spanId: 'child',
        parentSpanId: 'root',
        sequence: 1,
        component: 'D',
        operation: 'Op2',
      }),
    ];
    const { nodes, edges } = buildGraph({
      spans,
      traceStatus: 'Success',
      slowThresholdMicros: 250_000,
      stepTextWidth: estimatedStepTextWidth,
    });

    const fixture = TestBed.createComponent(FlowGraphComponent);
    fixture.componentRef.setInput('nodes', nodes);
    fixture.componentRef.setInput('edges', edges);
    fixture.componentRef.setInput('selectedNodeId', 'root');
    await fixture.whenStable();

    const nodeElements: Element[] = Array.from(
      fixture.nativeElement.querySelectorAll('.flow-graph__node'),
    );
    const rootNode = nodeElements.find(
      (el) => el.querySelector('.flow-graph__node-operation')?.textContent === 'Op',
    );
    const childNode = nodeElements.find(
      (el) => el.querySelector('.flow-graph__node-operation')?.textContent === 'Op2',
    );

    expect(rootNode?.getAttribute('aria-pressed')).toBe('true');
    expect(childNode?.getAttribute('aria-pressed')).toBe('false');
  });

  it('keeps the six visual states distinguishable using only text and aria-label, color removed', async () => {
    const realStatesSpans: FlowSpan[] = [
      span({
        spanId: 'completed',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Completed',
        status: 'Success',
        durationMicros: 1_000,
      }),
    ];
    const slowSpans: FlowSpan[] = [
      span({
        spanId: 'slow',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Slow',
        status: 'Success',
        durationMicros: 999_999,
      }),
    ];
    const errorSpans: FlowSpan[] = [
      span({
        spanId: 'error',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Error',
        status: 'Error',
      }),
    ];
    const runningSpans: FlowSpan[] = [
      span({
        spanId: 'running',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Running',
        status: 'Running',
        endedAt: null,
        durationMicros: null,
      }),
    ];
    const waitingReal: FlowSpan[] = [
      span({
        spanId: 'wait-root',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Root',
        status: 'Running',
        endedAt: null,
        durationMicros: null,
      }),
    ];
    const waitingBlueprint: FlowSpan[] = [
      span({
        spanId: 'bp-wait-root',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Root',
      }),
      span({
        spanId: 'bp-waiting',
        parentSpanId: 'bp-wait-root',
        sequence: 1,
        component: 'C',
        operation: 'Waiting',
      }),
    ];
    const notExecutedReal: FlowSpan[] = [
      span({
        spanId: 'ne-root',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Root',
      }),
    ];
    const notExecutedBlueprint: FlowSpan[] = [
      span({
        spanId: 'bp-ne-root',
        parentSpanId: null,
        sequence: 0,
        component: 'C',
        operation: 'Root',
      }),
      span({
        spanId: 'bp-ne',
        parentSpanId: 'bp-ne-root',
        sequence: 1,
        component: 'C',
        operation: 'NotExecuted',
      }),
    ];

    const graphs = [
      buildGraph({
        spans: realStatesSpans,
        traceStatus: 'Success',
        slowThresholdMicros: 250_000,
        stepTextWidth: estimatedStepTextWidth,
      }),
      buildGraph({
        spans: slowSpans,
        traceStatus: 'Success',
        slowThresholdMicros: 250_000,
        stepTextWidth: estimatedStepTextWidth,
      }),
      buildGraph({
        spans: errorSpans,
        traceStatus: 'Error',
        slowThresholdMicros: 250_000,
        stepTextWidth: estimatedStepTextWidth,
      }),
      buildGraph({
        spans: runningSpans,
        traceStatus: 'Running',
        slowThresholdMicros: 250_000,
        stepTextWidth: estimatedStepTextWidth,
      }),
      buildGraph({
        spans: waitingReal,
        traceStatus: 'Running',
        slowThresholdMicros: 250_000,
        stepTextWidth: estimatedStepTextWidth,
        blueprintSpans: waitingBlueprint,
      }),
      buildGraph({
        spans: notExecutedReal,
        traceStatus: 'Success',
        slowThresholdMicros: 250_000,
        stepTextWidth: estimatedStepTextWidth,
        blueprintSpans: notExecutedBlueprint,
      }),
    ];

    const observedSignatures = new Set<string>();

    for (const graph of graphs) {
      const fixture = TestBed.createComponent(FlowGraphComponent);
      fixture.componentRef.setInput('nodes', graph.nodes);
      fixture.componentRef.setInput('edges', graph.edges);
      await fixture.whenStable();

      // Only the state-under-test node matters here (the "Root"/ghost scaffolding spans share
      // the same graph); it is the one whose operation name names the state being tested.
      const relevantOperations = new Set([
        'Completed',
        'Slow',
        'Error',
        'Running',
        'Waiting',
        'NotExecuted',
      ]);
      const nodeElements: Element[] = Array.from(
        fixture.nativeElement.querySelectorAll('.flow-graph__node'),
      );

      for (const nodeElement of nodeElements) {
        const operation = nodeElement.querySelector('.flow-graph__node-operation')?.textContent;
        if (!operation || !relevantOperations.has(operation)) {
          continue;
        }

        const stateText = nodeElement.querySelector('.flow-graph__node-state')?.textContent ?? '';
        const ariaLabel = nodeElement.getAttribute('aria-label') ?? '';
        // Signature built only from non-color attributes: text content and aria-label.
        observedSignatures.add(`${stateText}|${ariaLabel}`);
      }
    }

    expect(observedSignatures.size).toBe(6);
  });

  it('resets pan/zoom when the node set changes, instead of leaving a stale transform that paints content outside the canvas', async () => {
    const liveSpans: FlowSpan[] = [
      span({ spanId: 'a', parentSpanId: null, sequence: 0, component: 'A', operation: 'Op' }),
      span({ spanId: 'b', parentSpanId: 'a', sequence: 1, component: 'B', operation: 'Op' }),
      span({ spanId: 'c', parentSpanId: 'b', sequence: 2, component: 'C', operation: 'Op' }),
    ];
    const liveGraph = buildGraph({
      spans: liveSpans,
      traceStatus: 'Success',
      slowThresholdMicros: 250_000,
      stepTextWidth: estimatedStepTextWidth,
    });

    const fixture = TestBed.createComponent(FlowGraphComponent);
    fixture.componentRef.setInput('nodes', liveGraph.nodes);
    fixture.componentRef.setInput('edges', liveGraph.edges);
    await fixture.whenStable();

    const svg: SVGSVGElement = fixture.nativeElement.querySelector('.flow-graph');
    const zoomLayer: SVGGElement = fixture.nativeElement.querySelector('.flow-graph__zoom-layer');

    svg.dispatchEvent(
      new WheelEvent('wheel', {
        bubbles: true,
        cancelable: true,
        deltaY: -100,
        clientX: 10,
        clientY: 10,
      }),
    );
    await fixture.whenStable();

    expect(zoomLayer.getAttribute('transform')).not.toBe('translate(0,0) scale(1)');

    const replaySpans: FlowSpan[] = [liveSpans[0]];
    const replayGraph = buildGraph({
      spans: replaySpans,
      traceStatus: 'Running',
      slowThresholdMicros: 250_000,
      stepTextWidth: estimatedStepTextWidth,
    });
    fixture.componentRef.setInput('nodes', replayGraph.nodes);
    fixture.componentRef.setInput('edges', replayGraph.edges);
    await fixture.whenStable();

    expect(zoomLayer.getAttribute('transform')).toBe('translate(0,0) scale(1)');
  });

  describe('operation tooltip', () => {
    const shortOperation = 'GET /orders';
    const longOperation =
      'GET /api/orders/{id:int}/items/{itemId:int}/history/{year:int}/{month:int}';

    async function renderNodes(operations: string[]): Promise<HTMLElement> {
      const spans = operations.map((operation, index) =>
        span({
          spanId: `s${index}`,
          parentSpanId: index === 0 ? null : 's0',
          sequence: index,
          component: 'Minimal API',
          operation,
        }),
      );
      const { nodes, edges } = buildGraph({
        spans,
        traceStatus: 'Success',
        slowThresholdMicros: 250_000,
        stepTextWidth: estimatedStepTextWidth,
      });
      const fixture = TestBed.createComponent(FlowGraphComponent);
      fixture.componentRef.setInput('nodes', nodes);
      fixture.componentRef.setInput('edges', edges);
      await fixture.whenStable();
      return fixture.nativeElement;
    }

    function nodeFor(root: HTMLElement, visibleOperation: string): Element {
      const found = Array.from(root.querySelectorAll('.flow-graph__node')).find(
        (node) =>
          node.querySelector('.flow-graph__node-operation')?.textContent === visibleOperation,
      );
      expect(found, `no node shows "${visibleOperation}"`).toBeDefined();
      return found as Element;
    }

    it('carries the whole operation as the node tooltip when the label is cut', async () => {
      const root = await renderNodes([shortOperation, longOperation]);

      const labels = Array.from(
        root.querySelectorAll('.flow-graph__node .flow-graph__node-operation'),
      ).map((label) => label.textContent as string);
      const cutLabel = labels.find((label) => label.endsWith('…')) as string;
      expect(cutLabel).toBeDefined();

      const tooltip = nodeFor(root, cutLabel).querySelector('title');
      expect(tooltip?.textContent).toBe(longOperation);
    });

    it('adds no tooltip to a node whose operation is shown whole', async () => {
      const root = await renderNodes([shortOperation, longOperation]);

      expect(nodeFor(root, shortOperation).querySelector('title')).toBeNull();
    });

    it('shows the whole operation of a step made wide enough for it, beside its duration', async () => {
      const operations = [
        'GetShippingStatus',
        'GetSummaryAsync',
        'GetManyInParallelAsync',
        'GetWithBusinessRuleAsync',
      ];
      const spans = operations.map((operation, index) =>
        span({
          spanId: `s${index}`,
          parentSpanId: index === 0 ? null : 's0',
          sequence: index,
          component: 'OrderService',
          operation,
          durationMicros: 12_345,
        }),
      );
      const { nodes, edges } = buildGraph({
        spans,
        traceStatus: 'Success',
        slowThresholdMicros: 250_000,
        stepTextWidth: estimatedStepTextWidth,
      });
      const fixture = TestBed.createComponent(FlowGraphComponent);
      fixture.componentRef.setInput('nodes', nodes);
      fixture.componentRef.setInput('edges', edges);
      await fixture.whenStable();

      const shown = Array.from(
        (fixture.nativeElement as HTMLElement).querySelectorAll(
          '.flow-graph__node .flow-graph__node-operation',
        ),
      ).map((label) => label.textContent);
      expect(shown).toEqual(operations);
    });
  });

  describe('N+1 badge', () => {
    it('widens the badge with the count, so the number never runs over the icon', async () => {
      const iconEndPx = 15;
      const narrowestCharPx = 6;
      const badgeFor = async (queries: number) => {
        const spans = [
          span({
            spanId: 'root',
            parentSpanId: null,
            sequence: 0,
            component: 'C',
            operation: 'Op',
          }),
          ...Array.from({ length: queries }, (_, index) =>
            span({
              spanId: `query-${index}`,
              parentSpanId: 'root',
              sequence: index + 1,
              component: 'OrderRepository',
              operation: 'SELECT Orders',
              type: 'Database' as ComponentType,
            }),
          ),
        ];
        const fixture = TestBed.createComponent(FlowGraphComponent);
        const graph = buildGraph({
          spans,
          traceStatus: 'Success',
          slowThresholdMicros: 250_000,
          stepTextWidth: estimatedStepTextWidth,
        });
        fixture.componentRef.setInput('nodes', graph.nodes);
        fixture.componentRef.setInput('edges', graph.edges);
        await fixture.whenStable();
        const badge = fixture.nativeElement.querySelector('.flow-graph__node-badge') as Element;
        const text = badge.querySelector('text')!;
        return {
          width: Number(badge.querySelector('.flow-graph__node-badge-bg')!.getAttribute('width')),
          textX: Number(text.getAttribute('x')),
          centered: text.getAttribute('text-anchor') === 'middle',
          label: text.textContent!.trim(),
        };
      };

      const small = await badgeFor(3);
      const large = await badgeFor(100);

      for (const badge of [small, large]) {
        expect(badge.centered).toBe(false);
        expect(badge.textX).toBeGreaterThan(iconEndPx);
        expect(badge.width).toBeGreaterThan(badge.textX + badge.label.length * narrowestCharPx);
      }
      expect(large.width).toBeGreaterThan(small.width);
    });

    it('renders the badge only on nodes with a non-null nPlusOneCount, with the real count in its text', async () => {
      const spans: FlowSpan[] = [
        span({ spanId: 'root', parentSpanId: null, sequence: 0, component: 'C', operation: 'Op' }),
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
        span({
          spanId: 'query-3',
          parentSpanId: 'root',
          sequence: 3,
          component: 'OrderRepository',
          operation: 'SELECT Orders',
          type: 'Database' as ComponentType,
        }),
      ];
      const { nodes, edges } = buildGraph({
        spans,
        traceStatus: 'Success',
        slowThresholdMicros: 250_000,
        stepTextWidth: estimatedStepTextWidth,
      });

      const fixture = TestBed.createComponent(FlowGraphComponent);
      fixture.componentRef.setInput('nodes', nodes);
      fixture.componentRef.setInput('edges', edges);
      await fixture.whenStable();

      const nodeElements: Element[] = Array.from(
        fixture.nativeElement.querySelectorAll('.flow-graph__node'),
      );
      const rootNode = nodeElements.find(
        (el) => el.querySelector('.flow-graph__node-operation')?.textContent === 'Op',
      );
      const queryNode = nodeElements.find(
        (el) => el.querySelector('.flow-graph__node-badge') !== null,
      );

      expect(rootNode?.querySelector('.flow-graph__node-badge')).toBeNull();
      expect(queryNode?.querySelector('.flow-graph__node-badge-text')?.textContent?.trim()).toBe(
        '×3',
      );
    });
  });

  describe('auto-fit (M3)', () => {
    function rootOnly() {
      const spans: FlowSpan[] = [
        span({ spanId: 'root', parentSpanId: null, sequence: 0, component: 'C', operation: 'Op' }),
      ];
      return buildGraph({
        spans,
        traceStatus: 'Success',
        slowThresholdMicros: 250_000,
        stepTextWidth: estimatedStepTextWidth,
      });
    }

    function rootAndChild() {
      const spans: FlowSpan[] = [
        span({ spanId: 'root', parentSpanId: null, sequence: 0, component: 'C', operation: 'Op' }),
        span({
          spanId: 'child',
          parentSpanId: 'root',
          sequence: 1,
          component: 'D',
          operation: 'Op2',
        }),
      ];
      return buildGraph({
        spans,
        traceStatus: 'Success',
        slowThresholdMicros: 250_000,
        stepTextWidth: estimatedStepTextWidth,
      });
    }

    it('does not auto-fit again after a manual zoom, even when a new node changes the viewBox', async () => {
      const first = rootOnly();
      const fixture = TestBed.createComponent(FlowGraphComponent);
      fixture.componentRef.setInput('nodes', first.nodes);
      fixture.componentRef.setInput('edges', first.edges);
      await fixture.whenStable();

      fixture.componentInstance.zoomIn();
      const zoomToFitSpy = vi.spyOn(fixture.componentInstance, 'zoomToFit');

      const second = rootAndChild();
      fixture.componentRef.setInput('nodes', second.nodes);
      fixture.componentRef.setInput('edges', second.edges);
      await fixture.whenStable();

      expect(zoomToFitSpy).not.toHaveBeenCalled();
    });

    it('auto-fits on the very first render, with no manual interaction yet', async () => {
      const first = rootOnly();
      const fixture = TestBed.createComponent(FlowGraphComponent);
      fixture.componentRef.setInput('nodes', first.nodes);
      fixture.componentRef.setInput('edges', first.edges);
      await fixture.whenStable();

      const zoomToFitSpy = vi.spyOn(fixture.componentInstance, 'zoomToFit');
      const second = rootAndChild();
      fixture.componentRef.setInput('nodes', second.nodes);
      fixture.componentRef.setInput('edges', second.edges);
      await fixture.whenStable();

      expect(zoomToFitSpy).toHaveBeenCalled();
    });

    it('re-arms auto-fit for future updates once the user clicks "fit to screen" again', async () => {
      const first = rootOnly();
      const fixture = TestBed.createComponent(FlowGraphComponent);
      fixture.componentRef.setInput('nodes', first.nodes);
      fixture.componentRef.setInput('edges', first.edges);
      await fixture.whenStable();

      fixture.componentInstance.zoomIn();
      fixture.componentInstance.zoomToFit();
      const zoomToFitSpy = vi.spyOn(fixture.componentInstance, 'zoomToFit');

      const second = rootAndChild();
      fixture.componentRef.setInput('nodes', second.nodes);
      fixture.componentRef.setInput('edges', second.edges);
      await fixture.whenStable();

      expect(zoomToFitSpy).toHaveBeenCalled();
    });
  });

  describe('legend', () => {
    it('renders exactly the states a node can actually have, cancelled included and timeout never', async () => {
      const fixture = TestBed.createComponent(FlowGraphComponent);
      fixture.componentRef.setInput('nodes', []);
      fixture.componentRef.setInput('edges', []);
      await fixture.whenStable();

      const labels = Array.from(
        fixture.nativeElement.querySelectorAll('.flow-graph__legend-item span:last-child'),
      ).map((el) => (el as Element).textContent);

      // pt-BR is the default language.
      expect(labels).toEqual([
        'Aguardando',
        'Em execução',
        'Concluído',
        'Lento',
        'Erro',
        'Não executado',
        'Cancelado',
      ]);
      expect(labels).not.toContain('Tempo esgotado');
    });
  });
});
