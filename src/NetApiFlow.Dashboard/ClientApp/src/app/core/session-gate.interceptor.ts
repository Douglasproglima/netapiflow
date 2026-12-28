import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { SessionGateService } from './session-gate.service';

export const SESSION_ROUTE = 'api/session';

function isDashboardApiCall(url: string): boolean {
  return url.startsWith('api/') && url.split('?')[0] !== SESSION_ROUTE;
}

export const sessionGateInterceptor: HttpInterceptorFn = (request, next) => {
  const gate = inject(SessionGateService);

  return next(request).pipe(
    catchError((error: unknown) => {
      if (
        error instanceof HttpErrorResponse &&
        error.status === 401 &&
        isDashboardApiCall(request.url)
      ) {
        gate.requireToken();
      }
      return throwError(() => error);
    }),
  );
};
