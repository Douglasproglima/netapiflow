import { HttpParams } from '@angular/common/http';
import { FlowTraceSummary, PagedResult } from './models';

const DEFAULT_PAGE_SIZE = 50;

type Comparison = (left: FlowTraceSummary, right: FlowTraceSummary) => number;

export function filterTheRecordedList(
  recorded: PagedResult<FlowTraceSummary>,
  params: HttpParams,
  now: number,
): PagedResult<FlowTraceSummary> {
  const sinceTheLastRecordedTrace = now - newestStart(recorded.items);
  const matching = recorded.items
    .map((trace) => startedAsIfNow(trace, sinceTheLastRecordedTrace))
    .filter((trace) => matchesEveryFilter(trace, params));
  const sorted = [...matching].sort(comparisonFor(params));
  const pageSize = positiveNumber(params.get('pageSize')) ?? DEFAULT_PAGE_SIZE;
  const page = positiveNumber(params.get('page')) ?? 1;

  return {
    items: sorted.slice((page - 1) * pageSize, page * pageSize),
    totalCount: matching.length,
  };
}

function startedAsIfNow(trace: FlowTraceSummary, sinceTheLastRecordedTrace: number) {
  const startedAt = new Date(Date.parse(trace.startedAt) + sinceTheLastRecordedTrace);
  return { ...trace, startedAt: startedAt.toISOString() };
}

function matchesEveryFilter(trace: FlowTraceSummary, params: HttpParams): boolean {
  const status = params.get('status');
  const method = params.get('method');
  const route = params.get('route');
  const from = params.get('from');
  const to = params.get('to');
  const minDurationMicros = params.get('minDurationMicros');
  const startedAt = Date.parse(trace.startedAt);

  return (
    (status === null || trace.status.toLowerCase() === status.toLowerCase()) &&
    (method === null || trace.method.toLowerCase() === method.toLowerCase()) &&
    (route === null || withoutConstraints(trace.routeTemplate) === withoutConstraints(route)) &&
    (from === null || startedAt >= Date.parse(from)) &&
    (to === null || startedAt <= Date.parse(to)) &&
    (minDurationMicros === null ||
      (trace.durationMicros !== null && trace.durationMicros >= Number(minDurationMicros)))
  );
}

function withoutConstraints(routeTemplate: string): string {
  const withLeadingSlash = routeTemplate.startsWith('/') ? routeTemplate : `/${routeTemplate}`;
  return withLeadingSlash.replace(/\{([^}:]+):[^}]*\}/g, '{$1}');
}

function newestStart(traces: FlowTraceSummary[]): number {
  return Math.max(...traces.map((trace) => Date.parse(trace.startedAt)));
}

function positiveNumber(value: string | null): number | undefined {
  const parsed = Number(value);
  return value !== null && Number.isInteger(parsed) && parsed > 0 ? parsed : undefined;
}

const FIELD_VALUES: Readonly<Record<string, (trace: FlowTraceSummary) => string | number | null>> =
  {
    startedAt: (trace) => Date.parse(trace.startedAt),
    duration: (trace) => trace.durationMicros,
    httpStatus: (trace) => trace.httpStatus,
    method: (trace) => trace.method.toLowerCase(),
    route: (trace) => trace.routeTemplate.toLowerCase(),
  };

function comparisonFor(params: HttpParams): Comparison {
  const byField = FIELD_VALUES[params.get('sort') ?? 'startedAt'] ?? FIELD_VALUES['startedAt'];
  const direction = params.get('order') === 'asc' ? 1 : -1;
  return (left, right) =>
    withNullsLast(byField, direction)(left, right) || newestFirstThenById(left, right);
}

function withNullsLast(
  valueOf: (trace: FlowTraceSummary) => string | number | null,
  direction: number,
): Comparison {
  return (left, right) => {
    const leftValue = valueOf(left);
    const rightValue = valueOf(right);
    if (leftValue === rightValue) {
      return 0;
    }
    if (leftValue === null) {
      return 1;
    }
    if (rightValue === null) {
      return -1;
    }
    return (leftValue < rightValue ? -1 : 1) * direction;
  };
}

function newestFirstThenById(left: FlowTraceSummary, right: FlowTraceSummary): number {
  return (
    Date.parse(right.startedAt) - Date.parse(left.startedAt) ||
    left.traceId.localeCompare(right.traceId)
  );
}
