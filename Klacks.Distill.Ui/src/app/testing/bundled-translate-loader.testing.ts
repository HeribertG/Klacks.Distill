// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Translation loader for specs: returns the language files of src/assets/i18n at once (no HTTP request), English for a
 * language without a file, so a spec can switch the language and read the texts synchronously.
 */
import { TranslateLoader } from '@ngx-translate/core';
import { Observable, of } from 'rxjs';
import de from '../../assets/i18n/de.json';
import en from '../../assets/i18n/en.json';
import fr from '../../assets/i18n/fr.json';
import it from '../../assets/i18n/it.json';

const CATALOGUES: Readonly<Record<string, Record<string, string>>> = { de, en, fr, it };

export class BundledTranslateLoader implements TranslateLoader {
  getTranslation(lang: string): Observable<Record<string, string>> {
    return of(CATALOGUES[lang] ?? en);
  }
}
