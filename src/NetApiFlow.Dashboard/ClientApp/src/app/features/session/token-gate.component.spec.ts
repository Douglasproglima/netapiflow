import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { LanguageService } from '../../core/i18n/language.service';
import { TokenGateComponent, errorKeyFor } from './token-gate.component';

function render() {
  TestBed.configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(TokenGateComponent);
  fixture.detectChanges();
  const root: HTMLElement = fixture.nativeElement;
  return {
    fixture,
    root,
    backend: TestBed.inject(HttpTestingController),
    input: root.querySelector('input') as HTMLInputElement,
    form: root.querySelector('form') as HTMLFormElement,
  };
}

describe('TokenGateComponent', () => {
  it('sends the token in the Authorization header of a POST, never in the body or the URL', () => {
    const { form, input, backend } = render();
    input.value = 'the-token';

    form.dispatchEvent(new Event('submit'));

    const request = backend.expectOne('api/session');
    expect(request.request.method).toBe('POST');
    expect(request.request.headers.get('Authorization')).toBe('Bearer the-token');
    expect(request.request.body).toBeNull();
    expect(request.request.urlWithParams).toBe('api/session');
  });

  it('clears the field as soon as the token is sent, so the page does not keep it', () => {
    const { form, input } = render();
    input.value = 'the-token';

    form.dispatchEvent(new Event('submit'));

    expect(input.value).toBe('');
  });

  it('sends nothing when the field is empty', () => {
    const { form, backend } = render();

    form.dispatchEvent(new Event('submit'));

    backend.expectNone('api/session');
  });

  it('shows the rejected message and lets the person try again when the token is refused', () => {
    const { fixture, root, form, input, backend } = render();
    input.value = 'bad';

    form.dispatchEvent(new Event('submit'));
    backend.expectOne('api/session').flush(null, { status: 401, statusText: 'Unauthorized' });
    fixture.detectChanges();

    expect(root.querySelector('[role="alert"]')?.textContent).toContain(
      TestBed.inject(LanguageService).translate('tokenGate.error.rejected'),
    );
    expect((root.querySelector('button') as HTMLButtonElement).disabled).toBe(false);
  });

  it('keeps the token field a password field with no autocomplete', () => {
    const { input } = render();

    expect(input.type).toBe('password');
    expect(input.autocomplete).toBe('off');
  });

  it.each([
    [401, 'tokenGate.error.rejected'],
    [403, 'tokenGate.error.forbidden'],
    [404, 'tokenGate.error.notEnabled'],
    [405, 'tokenGate.error.notEnabled'],
    [0, 'tokenGate.error.network'],
    [500, 'tokenGate.error.network'],
  ])('maps the status %i to %s', (status, key) => {
    expect(errorKeyFor(status)).toBe(key);
  });
});
