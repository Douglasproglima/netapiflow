import { HttpErrorResponse, HttpEventType, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { tap } from 'rxjs';
import { StorageStatusService } from './storage-status.service';

const STORAGE_SCHEMA_MISSING_PROBLEM = 'urn:netapiflow:problem:storage-schema-missing';

function routeOf(url: string): string {
  return url.split('?')[0];
}

export const storageStatusInterceptor: HttpInterceptorFn = (request, next) => {
  const status = inject(StorageStatusService);
  const route = routeOf(request.urlWithParams);

  return next(request).pipe(
    tap({
      next: (event) => {
        if (event.type === HttpEventType.Response) {
          status.reportAnswered(route);
        }
      },
      error: (error: unknown) => {
        if (
          error instanceof HttpErrorResponse &&
          error.status === 503 &&
          error.error?.type === STORAGE_SCHEMA_MISSING_PROBLEM
        ) {
          status.reportMissingSchema(route);
        }
      },
    }),
  );
};
