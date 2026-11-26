// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Translation loader of ngx-translate that returns the two language files bundled with the app (no HTTP request, so an
 * updated build never meets a cached older language file). Every language other than German gets English.
 */
import { TranslateLoader } from '@ngx-translate/core';
import { Observable, of } from 'rxjs';
import de from '../../../i18n/de.json';
import en from '../../../i18n/en.json';

const GERMAN = 'de';

export class DistillTranslateLoader implements TranslateLoader {
  getTranslation(lang: string): Observable<Record<string, string>> {
    return of(lang === GERMAN ? de : en);
  }
}
