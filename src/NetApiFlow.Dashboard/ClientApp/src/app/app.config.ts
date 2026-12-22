import {
  ApplicationConfig,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
} from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { demoFixtureInterceptor } from './core/demo-fixture.interceptor';
import { sessionGateInterceptor } from './core/session-gate.interceptor';
import { storageStatusInterceptor } from './core/storage-status.interceptor';
import { environment } from '../environments/environment';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZonelessChangeDetection(),
    provideHttpClient(
      withInterceptors([
        storageStatusInterceptor,
        sessionGateInterceptor,
        ...(environment.isDemoMode ? [demoFixtureInterceptor] : []),
      ]),
    ),
    provideRouter(routes),
  ],
};
