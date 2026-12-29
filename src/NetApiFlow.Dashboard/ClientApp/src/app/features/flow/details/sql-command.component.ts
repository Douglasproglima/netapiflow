import { Component, input, linkedSignal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { TranslationKey } from '../../../core/i18n/translations';
import { copyToTheClipboard } from '../../../shared/clipboard';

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
    const copied = await copyToTheClipboard(this.command());
    if (spanId === this.spanId()) {
      this.copyOutcome.set(copied ? 'details.sql.copied' : 'details.sql.copyFailed');
    }
  }
}
