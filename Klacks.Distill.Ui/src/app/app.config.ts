// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Composition root of the Distill web UI: router, HTTP client, translations and the start of the language and theme
 * preferences.
 */
import { ApplicationConfig, importProvidersFrom, inject, provideAppInitializer } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { TranslateLoader, TranslateModule } from '@ngx-translate/core';
import { routes } from './app.routes';
import { LanguageService } from './application/preferences/language.service';
import { ThemeService } from './application/preferences/theme.service';
import { DistillTranslateLoader } from './infrastructure/i18n/distill-translate-loader';

const FALLBACK_LANGUAGE = 'en';

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(),
    importProvidersFrom(
      TranslateModule.forRoot({
        defaultLanguage: FALLBACK_LANGUAGE,
        loader: { provide: TranslateLoader, useClass: DistillTranslateLoader },
      }),
    ),
    provideAppInitializer(() => {
      inject(LanguageService).start();
      inject(ThemeService).start();
    }),
  ],
};
