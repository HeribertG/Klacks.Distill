// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Chooses and applies the UI language like the sister product: the stored choice, else the browser language when it is
 * one of the core languages, else English. The choice is kept as a preference and mirrored into the lang attribute of
 * the page; the translation loader fetches its language file.
 * @param language - The language in use
 * @param start - Applies the initial language and returns the load of its language file, which the app start waits for
 */
import { DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { Observable } from 'rxjs';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { CORE_LANGUAGES, DEFAULT_LANGUAGE } from '../../domain/constants/ui-languages.constants';
import { primaryLanguageSubtag } from '../../domain/helpers/primary-language-subtag.helper';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';

@Injectable({ providedIn: 'root' })
export class LanguageService {
  private readonly translate = inject(TranslateService);
  private readonly storage = inject(PreferenceStorageService);
  private readonly document = inject(DOCUMENT);

  readonly language = signal<UiLanguage>(this.resolveInitial());

  start(): Observable<unknown> {
    return this.apply(this.language());
  }

  setLanguage(language: UiLanguage): void {
    this.storage.write(StorageKeys.LANGUAGE, language);
    this.apply(language);
  }

  private resolveInitial(): UiLanguage {
    const stored = this.storage.read(StorageKeys.LANGUAGE);
    const browser = primaryLanguageSubtag(this.document.defaultView?.navigator.language ?? '');
    return this.supported(stored) ?? this.supported(browser) ?? DEFAULT_LANGUAGE;
  }

  private supported(code: string | null): UiLanguage | undefined {
    return CORE_LANGUAGES.find((language) => language === code);
  }

  private apply(language: UiLanguage): Observable<unknown> {
    const load = this.translate.use(language);
    this.document.documentElement.lang = language;
    this.language.set(language);
    return load;
  }
}
