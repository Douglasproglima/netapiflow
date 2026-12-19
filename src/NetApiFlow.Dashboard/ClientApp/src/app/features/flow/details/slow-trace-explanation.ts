import { ComponentStat, FlowSpan } from '../../../core/models';
import { ownTimeOfEachStep } from '../own-time';

export const MINIMUM_RUNS_TO_COMPARE = 10;
export const MINIMUM_TIMES_THE_MEDIAN = 3;
export const MINIMUM_MICROS_ABOVE_THE_MEDIAN = 5_000;

export type SlowTraceExplanation =
  | { kind: 'pointed'; spanId: string; label: string; durationMicros: number; medianMicros: number }
  | { kind: 'nothingStoodOut'; spanId: string; label: string; ownTimeMicros: number }
  | { kind: 'noHistory'; spanId: string; label: string; runs: number };

function statOf(stats: readonly ComponentStat[], span: FlowSpan): ComponentStat | undefined {
  return stats.find(
    (stat) => stat.component === span.component && stat.operation === span.operation,
  );
}

function stoodOutFromItsUsualTime(durationMicros: number, stat: ComponentStat): boolean {
  return (
    durationMicros >= stat.p95DurationMicros &&
    durationMicros >= MINIMUM_TIMES_THE_MEDIAN * stat.medianDurationMicros &&
    durationMicros - stat.medianDurationMicros >= MINIMUM_MICROS_ABOVE_THE_MEDIAN
  );
}

export function explainSlowTrace(
  spans: readonly FlowSpan[],
  stats: readonly ComponentStat[],
): SlowTraceExplanation | null {
  const finished = spans.filter((span) => span.durationMicros !== null);
  if (finished.length === 0) {
    return null;
  }

  const ownTime = ownTimeOfEachStep(finished);
  const ownTimeOf = (span: FlowSpan) => ownTime.get(span.spanId) ?? 0;
  const withMostOwnTime = (candidates: readonly FlowSpan[]) =>
    candidates.reduce((best, span) => (ownTimeOf(span) > ownTimeOf(best) ? span : best));
  const labelOf = (span: FlowSpan) => `${span.component}.${span.operation}`;

  const comparable = finished.filter((span) => {
    const stat = statOf(stats, span);
    return stat !== undefined && stat.executionCount >= MINIMUM_RUNS_TO_COMPARE;
  });

  const stoodOut = comparable.filter((span) =>
    stoodOutFromItsUsualTime(span.durationMicros ?? 0, statOf(stats, span)!),
  );
  if (stoodOut.length > 0) {
    const pointed = withMostOwnTime(stoodOut);
    return {
      kind: 'pointed',
      spanId: pointed.spanId,
      label: labelOf(pointed),
      durationMicros: pointed.durationMicros ?? 0,
      medianMicros: statOf(stats, pointed)!.medianDurationMicros,
    };
  }

  const topOwnTime = withMostOwnTime(finished);
  if (comparable.length === 0) {
    return {
      kind: 'noHistory',
      spanId: topOwnTime.spanId,
      label: labelOf(topOwnTime),
      runs: statOf(stats, topOwnTime)?.executionCount ?? 0,
    };
  }

  return {
    kind: 'nothingStoodOut',
    spanId: topOwnTime.spanId,
    label: labelOf(topOwnTime),
    ownTimeMicros: ownTimeOf(topOwnTime),
  };
}
