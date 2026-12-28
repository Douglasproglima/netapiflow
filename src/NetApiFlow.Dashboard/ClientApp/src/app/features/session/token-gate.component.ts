import { HttpClient, HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { SESSION_ROUTE } from '../../core/session-gate.interceptor';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { TranslationKey } from '../../core/i18n/translations';

const HTTP_UNAUTHORIZED = 401;
const HTTP_FORBIDDEN = 403;
const HTTP_NOT_FOUND = 404;
const HTTP_METHOD_NOT_ALLOWED = 405;

export function errorKeyFor(status: number): TranslationKey {
  switch (status) {
    case HTTP_UNAUTHORIZED:
      return 'tokenGate.error.rejected';
    case HTTP_FORBIDDEN:
      return 'tokenGate.error.forbidden';
    case HTTP_NOT_FOUND:
    case HTTP_METHOD_NOT_ALLOWED:
      return 'tokenGate.error.notEnabled';
    default:
      return 'tokenGate.error.network';
  }
}

@Component({
  selector: 'app-token-gate',
  imports: [TranslatePipe],
  templateUrl: './token-gate.component.html',
  styleUrl: './token-gate.component.scss',
})
export class TokenGateComponent {
  private readonly http = inject(HttpClient);
  private readonly document = inject(DOCUMENT);
  private readonly tokenInput = viewChild.required<ElementRef<HTMLInputElement>>('tokenInput');

  readonly submitting = signal(false);
  readonly errorKey = signal<TranslationKey | null>(null);

  submit(event: Event): void {
    event.preventDefault();
    const input = this.tokenInput().nativeElement;
    const token = input.value.trim();
    input.value = '';
    if (token === '' || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.errorKey.set(null);
    this.http
      .post(SESSION_ROUTE, null, { headers: new HttpHeaders({ Authorization: `Bearer ${token}` }) })
      .subscribe({
        next: () => this.document.location.reload(),
        error: (error: unknown) => {
          this.submitting.set(false);
          this.errorKey.set(errorKeyFor(error instanceof HttpErrorResponse ? error.status : 0));
          input.focus();
        },
      });
  }
}
