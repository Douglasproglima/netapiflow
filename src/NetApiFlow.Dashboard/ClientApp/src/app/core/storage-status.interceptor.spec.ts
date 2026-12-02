import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { StorageStatusService } from './storage-status.service';
import { storageStatusInterceptor } from './storage-status.interceptor';

const MISSING_SCHEMA_PROBLEM = {
  type: 'urn:netapiflow:problem:storage-schema-missing',
  title: 'The trace storage has no tables',
  status: 503,
  detail: 'Run the schema.sql.',
};

describe('storageStatusInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let status: StorageStatusService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([storageStatusInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
    status = TestBed.inject(StorageStatusService);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('flags the missing schema when a route answers the 503 of the storage', () => {
    http.get('api/traces?page=1').subscribe({ error: () => undefined });
    httpMock
      .expectOne('api/traces?page=1')
      .flush(MISSING_SCHEMA_PROBLEM, { status: 503, statusText: 'Service Unavailable' });

    expect(status.schemaMissing()).toBe(true);
  });

  it('clears the flag once the same route answers again, with another query', () => {
    http.get('api/traces?page=1').subscribe({ error: () => undefined });
    httpMock
      .expectOne('api/traces?page=1')
      .flush(MISSING_SCHEMA_PROBLEM, { status: 503, statusText: 'Service Unavailable' });

    http.get('api/traces?page=2').subscribe();
    httpMock.expectOne('api/traces?page=2').flush({ items: [], totalCount: 0 });

    expect(status.schemaMissing()).toBe(false);
  });

  it('keeps the flag while another route is still answering the 503', () => {
    http.get('api/traces').subscribe({ error: () => undefined });
    httpMock
      .expectOne('api/traces')
      .flush(MISSING_SCHEMA_PROBLEM, { status: 503, statusText: 'Service Unavailable' });
    http.get('api/metrics').subscribe({ error: () => undefined });
    httpMock
      .expectOne('api/metrics')
      .flush(MISSING_SCHEMA_PROBLEM, { status: 503, statusText: 'Service Unavailable' });

    http.get('api/traces').subscribe();
    httpMock.expectOne('api/traces').flush({ items: [], totalCount: 0 });

    expect(status.schemaMissing()).toBe(true);
  });

  it('ignores a 503 that is not the one of the storage', () => {
    http.get('api/traces').subscribe({ error: () => undefined });
    httpMock
      .expectOne('api/traces')
      .flush(
        { type: 'about:blank', status: 503 },
        { status: 503, statusText: 'Service Unavailable' },
      );

    expect(status.schemaMissing()).toBe(false);
  });
});
