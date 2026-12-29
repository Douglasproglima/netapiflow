import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ANIMATION_MODULE_TYPE } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { environment } from '../../../../environments/environment';
import { LANGUAGE_STORAGE_KEY } from '../../../core/i18n/language.service';
import { HistoryComponent } from '../history.component';

const CONFIG = {
  slowThresholdMicros: 250_000,
  version: '0.9.0',
  tailSamplingEnabled: false,
  successSampleRate: 1,
  writeAllowed: true,
};

describe('History write actions', () => {
  let httpMock: HttpTestingController;
  let harness: RouterTestingHarness;

  async function mount(config: object | 'failed' = CONFIG): Promise<void> {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ANIMATION_MODULE_TYPE, useValue: 'NoopAnimations' },
        provideRouter([{ path: 'history', component: HistoryComponent }]),
      ],
    });
    httpMock = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create('/history?page=3');
    const configRequest = httpMock.expectOne('api/config');
    if (config === 'failed') {
      configRequest.flush('down', { status: 500, statusText: 'Internal Server Error' });
    } else {
      configRequest.flush(config);
    }
    listRequest().flush({ items: [], totalCount: 0 });
    await settle();
  }

  function listRequest() {
    return httpMock.expectOne(
      (request) => request.url === 'api/traces' && request.method === 'GET',
    );
  }

  async function settle(): Promise<void> {
    harness.detectChanges();
    await harness.fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve, 20));
    harness.detectChanges();
  }

  function button(label: string): HTMLButtonElement | undefined {
    return Array.from(document.querySelectorAll('button')).find(
      (candidate) => candidate.textContent?.trim() === label,
    );
  }

  function dialog(): Element | null {
    return document.querySelector('mat-dialog-container');
  }

  async function click(label: string): Promise<void> {
    button(label)!.click();
    await settle();
  }

  async function type(value: string): Promise<void> {
    const input = document.querySelector<HTMLInputElement>('#mark-deploy-name')!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    await settle();
  }

  async function submit(): Promise<void> {
    dialog()!.querySelector('form')!.dispatchEvent(new Event('submit'));
    await settle();
  }

  beforeEach(() => localStorage.setItem(LANGUAGE_STORAGE_KEY, 'en'));

  afterEach(() => {
    localStorage.removeItem(LANGUAGE_STORAGE_KEY);
    httpMock.verify();
    document.querySelectorAll('.cdk-overlay-container').forEach((overlay) => overlay.remove());
    environment.isDemoMode = false;
  });

  it('offers both actions to whoever can write', async () => {
    await mount();

    expect(button('Mark a deploy')).toBeDefined();
    expect(button('Clear traces')).toBeDefined();
  });

  it.each([
    ['the user can only read', { ...CONFIG, writeAllowed: false }],
    ['the field is missing', { ...CONFIG, writeAllowed: undefined }],
    ['GET /config failed', 'failed' as const],
  ])('hides both actions when %s', async (_reason, config) => {
    await mount(config);

    expect(button('Mark a deploy')).toBeUndefined();
    expect(button('Clear traces')).toBeUndefined();
  });

  it('hides both actions in the demo, whose recorded config says writeAllowed', async () => {
    environment.isDemoMode = true;

    await mount();

    expect(button('Mark a deploy')).toBeUndefined();
    expect(button('Clear traces')).toBeUndefined();
  });

  it('opens one dialog for two quick activations of the button', async () => {
    await mount();

    button('Mark a deploy')!.click();
    button('Mark a deploy')!.click();
    await settle();

    expect(document.querySelectorAll('mat-dialog-container')).toHaveLength(1);
  });

  it('sends nothing when the clearing is cancelled', async () => {
    await mount();

    await click('Clear traces');
    await click('Cancel');

    httpMock.expectNone('api/traces');
    expect(dialog()).toBeNull();
  });

  it('clears once for two clicks, then reloads the first page and announces it', async () => {
    await mount();
    await click('Clear traces');

    const confirm = button('Delete all traces')!;
    confirm.click();
    confirm.click();
    await settle();
    httpMock.expectOne((request) => request.method === 'DELETE').flush(null);
    await settle();

    const reload = listRequest();
    expect(reload.request.params.get('page')).toBe('1');
    reload.flush({ items: [], totalCount: 0 });
    await settle();
    expect(document.body.textContent + harness.routeNativeElement!.textContent).toContain(
      'All traces were cleared.',
    );
  });

  it('does not mark a deploy with a blank name', async () => {
    await mount();
    await click('Mark a deploy');

    await type('   ');
    await submit();

    httpMock.expectNone('api/deploys');
  });

  it('marks once for two submits and says the name of the deploy', async () => {
    await mount();
    await click('Mark a deploy');
    await type(' v1.4.2 ');

    await submit();
    await submit();
    const request = httpMock.expectOne('api/deploys');
    expect(request.request.body).toEqual({ label: 'v1.4.2' });
    request.flush({ id: '1', label: 'v1.4.2', timestamp: '2026-12-28T12:00:00Z' });
    await settle();
    listRequest().flush({ items: [], totalCount: 0 });
    await settle();

    expect(dialog()).toBeNull();
    expect(harness.routeNativeElement!.textContent).toContain('Deploy v1.4.2 marked at');
  });

  it('shows the refusal of the server with its detail and keeps what was typed', async () => {
    await mount();
    await click('Mark a deploy');
    await type('v2');
    await submit();

    httpMock
      .expectOne('api/deploys')
      .flush({ detail: 'Origin does not match Host.' }, { status: 403, statusText: 'Forbidden' });
    await settle();

    expect(dialog()!.textContent).toContain('The server refused the request.');
    expect(dialog()!.textContent).toContain('Origin does not match Host.');
    expect(document.querySelector<HTMLInputElement>('#mark-deploy-name')!.value).toBe('v2');
  });

  it('says that the storage has no tables', async () => {
    await mount();
    await click('Clear traces');
    await click('Delete all traces');

    httpMock
      .expectOne((request) => request.method === 'DELETE')
      .flush(
        { type: 'urn:netapiflow:problem:storage-schema-missing' },
        { status: 503, statusText: 'Service Unavailable' },
      );
    await settle();

    expect(dialog()!.textContent).toContain('The trace storage has no tables yet.');
  });

  it('says it cannot tell what happened and reloads the list after any other error', async () => {
    await mount();
    await click('Clear traces');
    await click('Delete all traces');

    httpMock.expectOne((request) => request.method === 'DELETE').error(new ProgressEvent('error'));
    await settle();
    listRequest().flush({ items: [], totalCount: 0 });
    await settle();

    expect(dialog()!.textContent).toContain('Could not confirm the result.');
  });

  it('closes on 401, so the token screen is not left underneath', async () => {
    await mount();
    await click('Clear traces');
    await click('Delete all traces');

    httpMock
      .expectOne((request) => request.method === 'DELETE')
      .flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle();

    expect(dialog()).toBeNull();
  });
});
