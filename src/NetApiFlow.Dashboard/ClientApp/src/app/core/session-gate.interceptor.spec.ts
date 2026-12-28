import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { SessionGateService } from './session-gate.service';
import { sessionGateInterceptor } from './session-gate.interceptor';

function setup() {
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(withInterceptors([sessionGateInterceptor])),
      provideHttpClientTesting(),
    ],
  });
  return {
    http: TestBed.inject(HttpClient),
    backend: TestBed.inject(HttpTestingController),
    gate: TestBed.inject(SessionGateService),
  };
}

describe('sessionGateInterceptor', () => {
  it('asks for the token when a call to the dashboard API answers 401', () => {
    const { http, backend, gate } = setup();

    http.get('api/config').subscribe({ error: () => undefined });
    backend.expectOne('api/config').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(gate.needsToken()).toBe(true);
  });

  it('does not ask for the token when the call succeeds', () => {
    const { http, backend, gate } = setup();

    http.get('api/config').subscribe();
    backend.expectOne('api/config').flush({});

    expect(gate.needsToken()).toBe(false);
  });

  it('does not ask again when the exchange itself answers 401', () => {
    const { http, backend, gate } = setup();

    http.post('api/session', null).subscribe({ error: () => undefined });
    backend.expectOne('api/session').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(gate.needsToken()).toBe(false);
  });

  it('ignores a 401 from a call that is not the dashboard API', () => {
    const { http, backend, gate } = setup();

    http.get('assets/logo.svg').subscribe({ error: () => undefined });
    backend.expectOne('assets/logo.svg').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(gate.needsToken()).toBe(false);
  });
});
