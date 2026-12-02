import {
  ApplicationConfig,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
} from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { demoFixtureInterceptor } from './core/demo-fixture.interceptor';
import { storageStatusInterceptor } from './core/storage-status.interceptor';
import { environment } from '../environments/environment';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZonelessChangeDetection(),
    provideHttpClient(
      withInterceptors([
        storageStatusInterceptor,
        ...(environment.isDemoMode ? [demoFixtureInterceptor] : []),
      ]),
    ),
    provideRouter(routes),
  ],
};
