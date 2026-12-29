import { Component, input, linkedSignal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { TranslationKey } from '../../../core/i18n/translations';

@Component({
  selector: 'app-sql-command',
  templateUrl: './sql-command.component.html',
  styleUrl: './sql-command.component.scss',
  imports: [TranslatePipe],
})
export class SqlCommandComponent {
  readonly command = input.required<string>();
  readonly spanId = input.required<string>();

  readonly copyOutcome = linkedSignal<string, TranslationKey | null>({
    source: this.spanId,
    computation: () => null,
  });

  async copy(): Promise<void> {
    const spanId = this.spanId();
    const outcome = await this.writeToTheClipboard();
    if (spanId === this.spanId()) {
      this.copyOutcome.set(outcome);
    }
  }

  private async writeToTheClipboard(): Promise<TranslationKey> {
    try {
      if (!navigator.clipboard) {
        return 'details.sql.copyFailed';
      }
      await navigator.clipboard.writeText(this.command());
      return 'details.sql.copied';
    } catch {
      return 'details.sql.copyFailed';
    }
  }
}
