// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Composition root of the Distill web UI: router, HTTP client with its two interceptors (the request-guard header is
 * added before the 401 check sees the request), translations from the static language files (only the chosen language,
 * with the build key of src/build-info.ts) and the start of the theme and language preferences. The first page waits
 * until the language file is loaded.
 */
import { ApplicationConfig, importProvidersFrom, inject, provideAppInitializer } from '@angular/core';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { TranslateLoader, TranslateModule } from '@ngx-translate/core';
import { BUILD_INFO_VALUE } from '../build-info';
import { routes } from './app.routes';
import { LanguageService } from './application/preferences/language.service';
import { ThemeService } from './application/preferences/theme.service';
import { sessionExpiredInterceptor } from './application/session/session-expired.interceptor';
import { DistillTranslateLoader } from './infrastructure/i18n/distill-translate-loader';
import { distillRequestInterceptor } from './infrastructure/http/distill-request.interceptor';

const createTranslateLoader = (http: HttpClient): TranslateLoader => new DistillTranslateLoader(http, BUILD_INFO_VALUE.buildKey);

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withInterceptors([distillRequestInterceptor, sessionExpiredInterceptor])),
    importProvidersFrom(
      TranslateModule.forRoot({
        loader: { provide: TranslateLoader, useFactory: createTranslateLoader, deps: [HttpClient] },
      }),
    ),
    provideAppInitializer(() => {
      inject(ThemeService).start();
      return inject(LanguageService).start();
    }),
  ],
};
