import { HttpInterceptorFn } from '@angular/common/http';

export const storageStatusInterceptor: HttpInterceptorFn = (request, next) => next(request);
