import { HttpInterceptorFn } from '@angular/common/http';
import { demoFixtureInterceptor } from './demo-fixture.interceptor';

export const demoInterceptors: HttpInterceptorFn[] = [demoFixtureInterceptor];
