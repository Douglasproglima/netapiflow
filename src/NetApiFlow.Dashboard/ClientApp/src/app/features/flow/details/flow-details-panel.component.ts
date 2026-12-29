import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { ComponentStat, FlowTraceDetail, SpanDetail } from '../../../core/models';
import { formatDurationMicros } from '../../../shared/duration-format';
import { httpMethodTagClass } from '../../../shared/http-method-style';
import { buildWaterfall, computeUnexplainedTime } from './waterfall';
import {
  MINIMUM_RUNS_TO_COMPARE,
  SlowTraceExplanation,
  explainSlowTrace,
} from './slow-trace-explanation';
import { findNPlusOneGroup } from '../graph/graph-builder';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { TranslationKey } from '../../../core/i18n/translations';
import { formatStartedAtShort } from '../../../shared/started-at-format';
import { statusLabelKey } from '../../../shared/status-label';
import { SpanFailure } from '../span-failure';
import { SqlCommandComponent } from './sql-command.component';

const W3C_TRACE_ID_TAG = 'w3c.trace_id';
const GRPC_STATUS_CODE_TAG = 'rpc.grpc.status_code';
const GRPC_STATUS_NAMES: readonly string[] = [
  'OK',
  'CANCELLED',
  'UNKNOWN',
  'INVALID_ARGUMENT',
  'DEADLINE_EXCEEDED',
  'NOT_FOUND',
  'ALREADY_EXISTS',
  'PERMISSION_DENIED',
  'RESOURCE_EXHAUSTED',
  'FAILED_PRECONDITION',
  'ABORTED',
  'OUT_OF_RANGE',
  'UNIMPLEMENTED',
  'INTERNAL',
  'UNAVAILABLE',
  'DATA_LOSS',
  'UNAUTHENTICATED',
];
const SQL_TAG = 'sql';

/**
 * No span selected: request summary + waterfall. A span selected: its full
 * detail, including ancestors, children and the delta from the normal median duration of that
 * operation.
 */
@Component({
  selector: 'app-flow-details-panel',
  templateUrl: './flow-details-panel.component.html',
  styleUrl: './flow-details-panel.component.scss',
  imports: [RouterLink, SqlCommandComponent, TranslatePipe],
})
export class FlowDetailsPanelComponent {
  readonly trace = input.required<FlowTraceDetail>();
  readonly selectedSpan = input<SpanDetail | null>(null);
  readonly spanFailure = input<SpanFailure | null>(null);
  readonly slowThresholdMicros = input.required<number>();
  readonly componentStats = input<readonly ComponentStat[] | null>(null);
  readonly tailSamplingEnabled = input(false);
  readonly notExecutedCount = input(0);
  readonly notExecutedReference = input<{
    traceId: string;
    startedAt: string;
    chosen?: boolean;
  } | null>(null);
  readonly referenceCandidates = input<{ traceId: string; startedAt: string }[]>([]);
  readonly referenceNotice = input<'gone' | 'unavailable' | 'invalid' | null>(null);

  readonly referenceNoticeKey = computed<TranslationKey | null>(() => {
    switch (this.referenceNotice()) {
      case 'gone':
        return 'details.reference.gone';
      case 'unavailable':
        return 'details.reference.unavailable';
      case 'invalid':
        return 'details.reference.invalid';
      default:
        return null;
    }
  });
  readonly choosingReference = signal(false);

  readonly candidatesRequested = output<void>();
  readonly referenceChosen = output<string>();
  readonly referenceReset = output<void>();

  readonly candidateOptions = computed(() =>
    this.referenceCandidates().map((candidate) => ({
      traceId: candidate.traceId,
      label: `${candidate.traceId.slice(0, 8)} · ${formatStartedAtShort(new Date(candidate.startedAt))}`,
    })),
  );

  private readonly injector = inject(Injector);
  private readonly referenceSelect = viewChild<ElementRef<HTMLSelectElement>>('referenceSelect');
  private readonly referenceChange = viewChild<ElementRef<HTMLButtonElement>>('referenceChange');

  startChoosingReference(): void {
    this.choosingReference.set(true);
    this.candidatesRequested.emit();
    afterNextRender(() => this.referenceSelect()?.nativeElement.focus(), {
      injector: this.injector,
    });
  }

  pickReference(event: Event): void {
    const traceId = (event.target as HTMLSelectElement).value;
    if (traceId) {
      this.choosingReference.set(false);
      this.referenceChosen.emit(traceId);
      this.focusTheChangeAction();
    }
  }

  resetReference(): void {
    this.choosingReference.set(false);
    this.referenceReset.emit();
    this.focusTheChangeAction();
  }

  private focusTheChangeAction(): void {
    afterNextRender(() => this.referenceChange()?.nativeElement.focus(), {
      injector: this.injector,
    });
  }

  readonly referenceStartedAt = computed(() => {
    const reference = this.notExecutedReference();
    return reference ? formatStartedAtShort(new Date(reference.startedAt)) : '';
  });

  readonly backToSummary = output<void>();
  readonly jumpToSpan = output<string>();

  readonly waterfall = computed(() => buildWaterfall(this.trace(), this.slowThresholdMicros()));

  readonly slowTraceExplanation = computed<SlowTraceExplanation | null>(() => {
    const stats = this.componentStats();
    const trace = this.trace();
    const isSlow =
      trace.status !== 'Running' && (trace.durationMicros ?? 0) >= this.slowThresholdMicros();
    return stats && isSlow ? explainSlowTrace(trace.spans, stats) : null;
  });

  readonly explanationMessage = computed(() => {
    const explanation = this.slowTraceExplanation();
    const message = (key: TranslationKey, params: Record<string, string | number>) => ({
      key,
      params,
    });
    switch (explanation?.kind) {
      case 'pointed':
        return message('details.explanation.pointed', {
          step: explanation.label,
          duration: this.formatDuration(explanation.durationMicros),
          median: this.formatDuration(explanation.medianMicros),
        });
      case 'nothingStoodOut':
        return message('details.explanation.nothingStoodOut', {
          step: explanation.label,
          duration: this.formatDuration(explanation.ownTimeMicros),
        });
      case 'noHistory':
        return message('details.explanation.noHistory', {
          runs: explanation.runs,
          minimum: MINIMUM_RUNS_TO_COMPARE,
        });
      default:
        return null;
    }
  });

  readonly w3cTraceId = computed(() => this.trace().tags[W3C_TRACE_ID_TAG] ?? null);

  readonly grpcStatus = computed(() => {
    const code = this.trace().tags[GRPC_STATUS_CODE_TAG];
    return code === undefined ? null : { code, name: GRPC_STATUS_NAMES[Number(code)] ?? '' };
  });

  readonly unexplainedTimeValues = computed(() => {
    const unexplained = computeUnexplainedTime(this.trace());
    if (!unexplained) {
      return null;
    }

    const roundedPercent = unexplained.unexplainedPercent.toFixed(0);
    return {
      percent: roundedPercent === '0' && unexplained.unexplainedMicros > 0 ? '<1' : roundedPercent,
      unexplained: this.formatDuration(unexplained.unexplainedMicros),
      total: this.formatDuration(this.trace().durationMicros),
    };
  });

  readonly statusLabelKey = statusLabelKey;

  readonly executedCount = computed(() => this.trace().spans.length);

  /** siblings of the same shape as the selected span, anywhere in the trace. */
  readonly nPlusOneGroup = computed(() => {
    const selected = this.selectedSpan();
    return selected ? findNPlusOneGroup(this.trace().spans, selected.span.spanId) : [];
  });

  readonly sqlCommand = computed(() => {
    const span = this.selectedSpan()?.span;
    const command = span?.type === 'Database' ? span.tags[SQL_TAG] : undefined;
    return command?.trim() ? command : null;
  });

  jumpToFirstNPlusOne(): void {
    const first = this.nPlusOneGroup()[0];
    if (first) {
      this.jumpToSpan.emit(first.spanId);
    }
  }

  methodTagClass(method: string): string {
    return httpMethodTagClass(method);
  }

  isWarningLevel(level: string): boolean {
    return level === 'Warning';
  }

  formatDuration(micros: number | null): string {
    return formatDurationMicros(micros);
  }

  formatDelta(micros: number | null): string {
    if (micros === null) {
      return '—';
    }

    const sign = micros >= 0 ? '+' : '−';
    return `${sign}${formatDurationMicros(Math.abs(micros))}`;
  }

  /** `HH:mm:ss.SSS` in the viewer's local time (guide seção 6.6); the ISO string stays in `title`. */
  formatLocalTime(iso: string | null): string {
    if (!iso) {
      return '—';
    }

    const date = new Date(iso);
    const pad = (n: number, width = 2) => String(n).padStart(width, '0');
    return `${pad(date.getHours())}:${pad(date.getMinutes())}:${pad(date.getSeconds())}.${pad(date.getMilliseconds(), 3)}`;
  }
}
