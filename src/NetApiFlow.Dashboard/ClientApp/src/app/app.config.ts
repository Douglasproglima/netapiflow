import {
  ApplicationConfig,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
} from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, withNavigationErrorHandler } from '@angular/router';
import { routes } from './app.routes';
import { loadTheWholePageWhenAScreenFailsToLoad } from './core/screen-load-failure';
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
    provideRouter(routes, withNavigationErrorHandler(loadTheWholePageWhenAScreenFailsToLoad)),
  ],
};
