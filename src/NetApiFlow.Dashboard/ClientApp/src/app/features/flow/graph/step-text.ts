import { Injectable, Signal, computed, signal } from '@angular/core';
import { ComponentType } from '../../../core/models';
import { TRANSLATIONS } from '../../../core/i18n/translations';
import {
  GRAPH_NODE_VISUAL_STATES,
  NODE_STATE_PRESENTATION,
} from '../../../shared/node-state-presentation';

export type StepTextRole = 'component' | 'stateLine' | 'operation' | 'duration' | 'badge';

export type StepTextWidth = (text: string, role: StepTextRole) => number;

export interface StepTexts {
  component: string;
  operation: string;
  type: ComponentType;
  durationLabel: string;
}

export const STEP_TEXT_LEFT_PX = 48;
export const STEP_TEXT_RIGHT_MARGIN_PX = 10;
export const OPERATION_DURATION_GAP_PX = 8;
export const STATE_LINE_SEPARATOR = '\u00a0· ';

const STEP_MIN_WIDTH_PX = 184;
const STEP_MAX_WIDTH_PX = 320;
const STATE_LINE_LEFT_PX = 63;
const BADGE_TEXT_LEFT_PX = 19;
const BADGE_END_PADDING_PX = 7;
const LETTERS_KEPT_BEFORE_THE_CUT = 3;
const CUT_MARK = '…';
const ROUNDING_ROOM_PX = 0.5;

const UI_FONT = 'Inter, system-ui, sans-serif';
const MONO_FONT = "'JetBrains Mono', ui-monospace, monospace";

const FONT_OF_ROLE: Readonly<Record<StepTextRole, string>> = {
  component: `600 12px ${UI_FONT}`,
  stateLine: `500 11px ${UI_FONT}`,
  operation: `400 11px ${MONO_FONT}`,
  duration: `500 11px ${MONO_FONT}`,
  badge: `600 11px ${MONO_FONT}`,
};

const AVERAGE_LETTER_WIDTH_PX: Readonly<Record<StepTextRole, number>> = {
  component: 6.8,
  stateLine: 5.8,
  operation: 6.6,
  duration: 6.6,
  badge: 6.7,
};

export const estimatedStepTextWidth: StepTextWidth = (text, role) =>
  text.length * AVERAGE_LETTER_WIDTH_PX[role];

const EVERY_STATE_LABEL: readonly string[] = [
  ...new Set(
    Object.values(TRANSLATIONS).flatMap((dictionary) =>
      GRAPH_NODE_VISUAL_STATES.map((state) => dictionary[NODE_STATE_PRESENTATION[state].labelKey]),
    ),
  ),
];

export function stepWidthFor(texts: StepTexts, width: StepTextWidth): number {
  const operationAndDuration =
    width(texts.operation, 'operation') +
    (texts.durationLabel ? OPERATION_DURATION_GAP_PX + width(texts.durationLabel, 'duration') : 0);
  const widestStateLine = Math.max(
    ...EVERY_STATE_LABEL.map((label) =>
      width(`${label}${STATE_LINE_SEPARATOR}${texts.type}`, 'stateLine'),
    ),
  );

  return Math.min(
    STEP_MAX_WIDTH_PX,
    Math.max(
      STEP_MIN_WIDTH_PX,
      STEP_TEXT_LEFT_PX + operationAndDuration + STEP_TEXT_RIGHT_MARGIN_PX,
      STEP_TEXT_LEFT_PX + width(texts.component, 'component') + STEP_TEXT_RIGHT_MARGIN_PX,
      STATE_LINE_LEFT_PX + widestStateLine + STEP_TEXT_RIGHT_MARGIN_PX,
    ),
  );
}

export function visibleOperation(
  operation: string,
  durationLabel: string,
  stepWidth: number,
  width: StepTextWidth,
): string {
  const room =
    stepWidth -
    STEP_TEXT_LEFT_PX -
    STEP_TEXT_RIGHT_MARGIN_PX -
    (durationLabel ? width(durationLabel, 'duration') + OPERATION_DURATION_GAP_PX : 0) +
    ROUNDING_ROOM_PX;
  if (width(operation, 'operation') <= room) {
    return operation;
  }

  let fits = LETTERS_KEPT_BEFORE_THE_CUT;
  let tooLong = operation.length;
  while (tooLong - fits > 1) {
    const middle = Math.floor((fits + tooLong) / 2);
    if (width(`${operation.slice(0, middle)}${CUT_MARK}`, 'operation') <= room) {
      fits = middle;
    } else {
      tooLong = middle;
    }
  }

  return `${operation.slice(0, fits)}${CUT_MARK}`;
}

export function badgeWidthFor(label: string, width: StepTextWidth): number {
  return BADGE_TEXT_LEFT_PX + width(label, 'badge') + BADGE_END_PADDING_PX;
}

@Injectable({ providedIn: 'root' })
export class StepTextMeasure {
  private readonly context = measuringContext();
  private readonly fontLoads = signal(0);

  readonly width: Signal<StepTextWidth> = computed(() => {
    this.fontLoads();
    const context = this.context;
    if (context === null) {
      return estimatedStepTextWidth;
    }

    const measured = new Map<string, number>();
    return (text, role) => {
      const key = `${role}:${text}`;
      let textWidth = measured.get(key);
      if (textWidth === undefined) {
        context.font = FONT_OF_ROLE[role];
        textWidth = context.measureText(text).width;
        measured.set(key, textWidth);
      }

      return textWidth;
    };
  });

  constructor() {
    const fonts = typeof document === 'undefined' ? undefined : document.fonts;
    if (this.context !== null && fonts !== undefined) {
      void Promise.allSettled(Object.values(FONT_OF_ROLE).map((font) => fonts.load(font))).then(
        () => this.fontLoads.update((loads) => loads + 1),
      );
    }
  }
}

function measuringContext(): OffscreenCanvasRenderingContext2D | null {
  return typeof OffscreenCanvas === 'function' ? new OffscreenCanvas(1, 1).getContext('2d') : null;
}
