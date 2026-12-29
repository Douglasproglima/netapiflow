import {
  ApplicationConfig,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
} from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, withNavigationErrorHandler } from '@angular/router';
import { routes } from './app.routes';
import { loadTheWholePageWhenAScreenFailsToLoad } from './core/screen-load-failure';
import { demoInterceptors } from './core/demo-interceptors';
import { sessionGateInterceptor } from './core/session-gate.interceptor';
import { storageStatusInterceptor } from './core/storage-status.interceptor';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZonelessChangeDetection(),
    provideHttpClient(
      withInterceptors([storageStatusInterceptor, sessionGateInterceptor, ...demoInterceptors]),
    ),
    provideRouter(routes, withNavigationErrorHandler(loadTheWholePageWhenAScreenFailsToLoad)),
  ],
};
