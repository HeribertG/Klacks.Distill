// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Translation loader of ngx-translate, built like the sister product's: it fetches only the file of the chosen language
 * from the static assets (assets/i18n/<lang>.json); a language outside the core set gets English. The address carries the
 * build key (?v=<buildKey>), so once the build key changes a browser never reuses the file of an older build. A file
 * that cannot be loaded is reported with a console warning and gives an empty catalogue (the texts then show their keys)
 * instead of an error, so the app still starts.
 * @param http - HTTP client for the static language files
 * @param buildKey - Identity of the running build (src/build-info.ts)
 */
import { HttpClient } from '@angular/common/http';
import { TranslateLoader } from '@ngx-translate/core';
import { catchError, Observable, of } from 'rxjs';
import { CORE_LANGUAGES, DEFAULT_LANGUAGE } from '../../domain/constants/ui-languages.constants';

const LANGUAGE_FILE_FOLDER = './assets/i18n/';
const LANGUAGE_FILE_EXTENSION = '.json';
const BUILD_QUERY_PARAMETER = '?v=';

export class DistillTranslateLoader implements TranslateLoader {
  private readonly buildQuery: string;

  constructor(
    private readonly http: HttpClient,
    buildKey: string,
  ) {
    this.buildQuery = `${BUILD_QUERY_PARAMETER}${encodeURIComponent(buildKey)}`;
  }

  getTranslation(lang: string): Observable<Record<string, string>> {
    const language = CORE_LANGUAGES.find((core) => core === lang) ?? DEFAULT_LANGUAGE;
    const fileName = `${language}${LANGUAGE_FILE_EXTENSION}`;
    return this.http.get<Record<string, string>>(`${LANGUAGE_FILE_FOLDER}${fileName}${this.buildQuery}`).pipe(
      catchError((error: unknown) => {
        console.warn(`Language file ${fileName} could not be loaded; the texts show their keys.`, error);
        return of({});
      }),
    );
  }
}
