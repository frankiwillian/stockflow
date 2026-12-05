import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideBrowserGlobalErrorListeners,
  provideEnvironmentInitializer,
} from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { apiOriginInterceptor } from './api-origin';
import { routes } from './app.routes';
import { sessionInterceptor } from './auth/session-interceptor';
import { registerIcons } from './icons';
import { provideBrazil } from './locale';
import { wakeUpInterceptor } from './wake-up';
import { MatIconRegistry } from '@angular/material/icon';
import { DomSanitizer } from '@angular/platform-browser';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideBrazil(),
    provideRouter(routes, withComponentInputBinding()),
    // In this order: the token goes only to the paths of the Api, before they get its domain.
    provideHttpClient(
      withInterceptors([sessionInterceptor, wakeUpInterceptor, apiOriginInterceptor]),
    ),
    provideEnvironmentInitializer(() =>
      registerIcons(inject(MatIconRegistry), inject(DomSanitizer)),
    ),
  ],
};
