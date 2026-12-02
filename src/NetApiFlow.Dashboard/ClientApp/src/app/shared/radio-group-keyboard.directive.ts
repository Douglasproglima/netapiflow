import { Directive, ElementRef, afterEveryRender, inject } from '@angular/core';

const RADIO_SELECTOR = '[role="radio"]';

const STEP_BY_KEY: Readonly<Record<string, number>> = {
  ArrowRight: 1,
  ArrowDown: 1,
  ArrowLeft: -1,
  ArrowUp: -1,
};

@Directive({
  selector: '[role="radiogroup"]',
  host: { '(keydown)': 'moveWithTheArrowKeys($event)' },
})
export class RadioGroupKeyboardDirective {
  private readonly group = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  constructor() {
    afterEveryRender(() => this.letTabReachOnlyTheSelectedRadio());
  }

  moveWithTheArrowKeys(event: KeyboardEvent): void {
    if (event.altKey || event.ctrlKey || event.metaKey) {
      return;
    }

    const radios = this.radios();
    const current = radios.indexOf(event.target as HTMLElement);
    const next = this.indexToMoveTo(event.key, current, radios.length);
    if (current < 0 || next === null) {
      return;
    }

    event.preventDefault();
    radios[next].focus();
    radios[next].click();
  }

  private indexToMoveTo(key: string, current: number, count: number): number | null {
    if (key === 'Home') {
      return 0;
    }

    if (key === 'End') {
      return count - 1;
    }

    const step = STEP_BY_KEY[key];
    return step === undefined ? null : (current + step + count) % count;
  }

  private radios(): HTMLElement[] {
    return Array.from(this.group.querySelectorAll<HTMLElement>(RADIO_SELECTOR)).filter(
      (radio) => !radio.hasAttribute('disabled'),
    );
  }

  private letTabReachOnlyTheSelectedRadio(): void {
    const radios = this.radios();
    const selected =
      radios.find((radio) => radio.getAttribute('aria-checked') === 'true') ?? radios[0];
    for (const radio of radios) {
      radio.tabIndex = radio === selected ? 0 : -1;
    }
  }
}
