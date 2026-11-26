// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Chooses and applies the UI language: the stored choice, else German for a German browser and English otherwise. The
 * choice is kept as a preference and mirrored into the lang attribute of the page.
 * @param language - The language in use
 */
import { DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';

const GERMAN_PREFIX = 'de';
const SUPPORTED: readonly UiLanguage[] = ['de', 'en'];

@Injectable({ providedIn: 'root' })
export class LanguageService {
  private readonly translate = inject(TranslateService);
  private readonly storage = inject(PreferenceStorageService);
  private readonly document = inject(DOCUMENT);

  readonly language = signal<UiLanguage>(this.resolveInitial());

  start(): void {
    this.apply(this.language());
  }

  setLanguage(language: UiLanguage): void {
    this.storage.write(StorageKeys.LANGUAGE, language);
    this.apply(language);
  }

  private resolveInitial(): UiLanguage {
    const stored = this.storage.read(StorageKeys.LANGUAGE);
    const known = SUPPORTED.find((language) => language === stored);
    if (known) return known;
    const browser = this.document.defaultView?.navigator.language ?? '';
    return browser.toLowerCase().startsWith(GERMAN_PREFIX) ? 'de' : 'en';
  }

  private apply(language: UiLanguage): void {
    this.translate.use(language);
    this.document.documentElement.lang = language;
    this.language.set(language);
  }
}
