import { FlowSpan } from '../../core/models';

export function originBehindTheFailure(spans: FlowSpan[]): FlowSpan | null {
  const origins = spans.filter((span) => span.isErrorOrigin);
  if (origins.length < 2) {
    return origins[0] ?? null;
  }

  const depthOf = depthsIn(spans);
  const failed = spans.filter((span) => span.status !== 'Success' && span.errorType !== null);
  const topmost = lastToEnd(shallowest(failed, depthOf));
  if (!topmost) {
    return origins[0];
  }

  const thrownThere = lastToEnd(origins.filter((span) => haveTheSameException(span, topmost)));
  return thrownThere ?? originBelowTheWrapper(topmost, spans, origins, depthOf) ?? origins[0];
}

function originBelowTheWrapper(
  wrapper: FlowSpan,
  spans: FlowSpan[],
  origins: FlowSpan[],
  depthOf: Map<string, number>,
): FlowSpan | undefined {
  const carriers = spans.filter(
    (span) => haveTheSameException(span, wrapper) && isWithin(span, wrapper.spanId, spans),
  );
  const deepest = Math.max(...carriers.map((span) => depthOf.get(span.spanId) ?? 0));
  const last = lastToEnd(carriers.filter((span) => depthOf.get(span.spanId) === deepest));
  return last && lastToEnd(origins.filter((span) => isWithin(span, last.spanId, spans)));
}

function haveTheSameException(one: FlowSpan, other: FlowSpan): boolean {
  return one.errorType === other.errorType && one.errorMessage === other.errorMessage;
}

function parentsIn(spans: FlowSpan[]): Map<string, string | null> {
  return new Map(spans.map((span) => [span.spanId, span.parentSpanId]));
}

function lineageOf(spanId: string, parents: Map<string, string | null>): string[] {
  const lineage: string[] = [];
  let current: string | null = spanId;
  while (current !== null && parents.has(current) && !lineage.includes(current)) {
    lineage.push(current);
    current = parents.get(current) ?? null;
  }

  return lineage;
}

function depthsIn(spans: FlowSpan[]): Map<string, number> {
  const parents = parentsIn(spans);
  return new Map(spans.map((span) => [span.spanId, lineageOf(span.spanId, parents).length]));
}

function isWithin(span: FlowSpan, ancestorId: string, spans: FlowSpan[]): boolean {
  return lineageOf(span.spanId, parentsIn(spans)).includes(ancestorId);
}

function shallowest(spans: FlowSpan[], depthOf: Map<string, number>): FlowSpan[] {
  const least = Math.min(...spans.map((span) => depthOf.get(span.spanId) ?? 0));
  return spans.filter((span) => depthOf.get(span.spanId) === least);
}

function lastToEnd(spans: FlowSpan[]): FlowSpan | undefined {
  return [...spans].sort((one, other) => endOf(one) - endOf(other)).at(-1);
}

function endOf(span: FlowSpan): number {
  return span.endedAt ? Date.parse(span.endedAt) : 0;
}
