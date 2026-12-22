import { Component, OnDestroy, computed, inject, signal } from '@angular/core';
import { Subscription, auditTime, filter, merge, of, switchMap } from 'rxjs';
import { ApiService } from '../../../core/api.service';
import { ConfigService } from '../../../core/config.service';
import { SSE_REFRESH_AUDIT_MS, SseService } from '../../../core/sse.service';
import { formatDurationMicrosCompact } from '../../../shared/duration-format';
import { catchAsResult } from '../../../shared/observable-result';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { TranslationKey } from '../../../core/i18n/translations';

export type MetricCardIcon = 'traces' | 'success' | 'errors' | 'avg' | 'max' | 'steps';
export type MetricCardTint = 'flow' | 'success' | 'warning' | 'danger' | 'idle';

const SPARKLINE_SAMPLE_SIZE = 50;
const SPARKLINE_VIEWBOX_WIDTH = 120;
const SPARKLINE_VIEWBOX_HEIGHT = 32;
const SPARKLINE_VERTICAL_PADDING = 3;

interface MetricCard {
  readonly labelKey: TranslationKey;
  readonly value: string;
  readonly valueUnit: string | null;
  readonly icon: MetricCardIcon;
  readonly tint: MetricCardTint;
  /** True when the value itself is noteworthy (e.g. errors > 0) and should stand out in color. */
  readonly highlight: boolean;
  readonly hintKey?: TranslationKey;
}

/** Splits a formatted duration like `"98.1 ms"` into its number and unit, so the unit can render smaller/muted. */
function splitDuration(formatted: string): { value: string; unit: string | null } {
  const spaceIndex = formatted.indexOf(' ');
  return spaceIndex < 0
    ? { value: formatted, unit: null }
    : { value: formatted.slice(0, spaceIndex), unit: formatted.slice(spaceIndex + 1) };
}

/**
 * The metric strip at the top of the `/flow` workspace: total traces,
 * success, errors, average/max latency and steps executed. `GET /metrics` already has every count
 * but steps executed, which is the sum of `executionCount` across `GET /metrics/components`
 * — a legitimate derivation from data already exposed, not a new contract. The latency
 * tiles switch to the warning tint when the value is at or above `GET /config`'s slow threshold.
 */
@Component({
  selector: 'app-metric-cards',
  templateUrl: './metric-cards.component.html',
  styleUrl: './metric-cards.component.scss',
  imports: [TranslatePipe],
})
export class MetricCardsComponent implements OnDestroy {
  private readonly api = inject(ApiService);
  private readonly config = inject(ConfigService);
  private readonly sse = inject(SseService);

  /** Every consumer below refreshes at most once per `SSE_REFRESH_AUDIT_MS` window (A2), each independently cancelling its own stale in-flight request. */
  private readonly traceCompleted$ = this.sse.events$.pipe(
    filter((event) => event.type === 'TraceCompleted'),
    auditTime(SSE_REFRESH_AUDIT_MS),
  );

  private readonly subscriptions = new Subscription();

  readonly loading = signal(true);
  readonly error = signal<TranslationKey | null>(null);
  readonly sparklineSampleSize = SPARKLINE_SAMPLE_SIZE;

  private readonly totalTraces = signal(0);
  private readonly errorCount = signal(0);
  private readonly cancelledCount = signal<number | null>(null);
  private readonly averageDurationMicros = signal(0);
  private readonly maxDurationMicros = signal(0);
  private readonly p95DurationMicros = signal(0);
  private readonly stepsExecuted = signal(0);
  private readonly slowThresholdMicros = signal(Infinity);
  private readonly sparklineDurations = signal<number[]>([]);

  readonly p95Value = computed(() =>
    splitDuration(formatDurationMicrosCompact(this.p95DurationMicros())),
  );

  /**
   * Below this many samples a sparkline is always a single straight segment between two points,
   * which conveys a delta, not a shape — the minimum for a bend to appear at all is three.
   */
  private static readonly SPARKLINE_MIN_SAMPLES = 3;

  readonly sparklineVisible = computed(
    () => this.sparklineDurations().length >= MetricCardsComponent.SPARKLINE_MIN_SAMPLES,
  );

  readonly sparklinePoints = computed(() => {
    const durations = this.sparklineDurations();
    if (durations.length === 0) {
      return '';
    }

    const max = Math.max(...durations);
    const min = Math.min(...durations);
    const range = max - min || 1;
    const stepX = durations.length > 1 ? SPARKLINE_VIEWBOX_WIDTH / (durations.length - 1) : 0;
    const drawableHeight = SPARKLINE_VIEWBOX_HEIGHT - SPARKLINE_VERTICAL_PADDING * 2;

    return durations
      .map((value, index) => {
        const x = index * stepX;
        const y = SPARKLINE_VERTICAL_PADDING + (1 - (value - min) / range) * drawableHeight;
        return `${x.toFixed(1)},${y.toFixed(1)}`;
      })
      .join(' ');
  });

  private successfulCard(): MetricCard {
    const cancelled = this.cancelledCount();
    const withoutErrors = this.totalTraces() - this.errorCount();
    const base = {
      labelKey: 'metrics.successful' as const,
      valueUnit: null,
      icon: 'success' as const,
      tint: 'success' as const,
      highlight: false,
    };
    return cancelled === null
      ? { ...base, value: `~${withoutErrors}`, hintKey: 'metrics.successful.hint' as const }
      : { ...base, value: String(withoutErrors - cancelled) };
  }

  readonly cards = computed<MetricCard[]>(() => {
    const threshold = this.slowThresholdMicros();
    const avg = splitDuration(formatDurationMicrosCompact(this.averageDurationMicros()));
    const max = splitDuration(formatDurationMicrosCompact(this.maxDurationMicros()));

    return [
      {
        labelKey: 'metrics.traces',
        value: String(this.totalTraces()),
        valueUnit: null,
        icon: 'traces',
        tint: 'flow',
        highlight: false,
      },
      {
        ...this.successfulCard(),
      },
      {
        labelKey: 'metrics.errors',
        value: String(this.errorCount()),
        valueUnit: null,
        icon: 'errors',
        tint: this.errorCount() > 0 ? 'danger' : 'idle',
        highlight: this.errorCount() > 0,
      },
      {
        labelKey: 'metrics.avgLatency',
        value: avg.value,
        valueUnit: avg.unit,
        icon: 'avg',
        tint: this.averageDurationMicros() >= threshold ? 'warning' : 'flow',
        highlight: false,
      },
      {
        labelKey: 'metrics.maxLatency',
        value: max.value,
        valueUnit: max.unit,
        icon: 'max',
        tint: this.maxDurationMicros() >= threshold ? 'warning' : 'flow',
        highlight: false,
      },
      {
        labelKey: 'metrics.stepsExecuted',
        value: String(this.stepsExecuted()),
        valueUnit: null,
        icon: 'steps',
        tint: 'flow',
        highlight: false,
      },
    ];
  });

  constructor() {
    this.config.config$.subscribe((config) =>
      this.slowThresholdMicros.set(config.slowThresholdMicros),
    );

    this.subscriptions.add(
      merge(of(undefined), this.traceCompleted$)
        .pipe(switchMap(() => catchAsResult(this.api.getMetrics({}))))
        .subscribe((result) => {
          if (!result.ok) {
            this.error.set('metrics.error');
            this.loading.set(false);
            return;
          }

          this.error.set(null);
          const summary = result.value;
          this.totalTraces.set(summary.totalTraces);
          this.errorCount.set(summary.errorCount);
          this.cancelledCount.set(summary.cancelledCount ?? null);
          this.averageDurationMicros.set(summary.averageDurationMicros);
          this.maxDurationMicros.set(summary.maxDurationMicros);
          this.p95DurationMicros.set(summary.p95DurationMicros);
          this.loading.set(false);
        }),
    );

    this.subscriptions.add(
      merge(of(undefined), this.traceCompleted$)
        .pipe(switchMap(() => catchAsResult(this.api.getComponentMetrics({}))))
        .subscribe((result) => {
          // Steps executed is a bonus figure on top of GET /metrics; its own failure doesn't block
          // the rest of the strip, which already has its own error state.
          if (!result.ok) {
            return;
          }

          const total = result.value.reduce((sum, stat) => sum + stat.executionCount, 0);
          this.stepsExecuted.set(total);
        }),
    );

    this.subscriptions.add(
      merge(of(undefined), this.traceCompleted$)
        .pipe(
          switchMap(() =>
            catchAsResult(this.api.getTraces({ page: 1, pageSize: SPARKLINE_SAMPLE_SIZE })),
          ),
        )
        .subscribe((result) => {
          // The sparkline is a supplementary visual on top of the p95 figure; its own failure
          // doesn't block the rest of the strip, which already has its own error state.
          if (!result.ok) {
            return;
          }

          this.sparklineDurations.set(
            result.value.items
              .map((trace) => trace.durationMicros)
              .filter((value): value is number => value !== null)
              .reverse(),
          );
        }),
    );
  }

  ngOnDestroy(): void {
    this.subscriptions.unsubscribe();
  }
}
