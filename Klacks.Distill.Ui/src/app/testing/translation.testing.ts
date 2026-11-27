// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The translation providers for component specs (the language files through the synchronous test loader) and the switch
 * to English, in which the specs read the texts.
 */
import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from './bundled-translate-loader.testing';

export const englishTranslation = () => importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } }));

export const useEnglish = (): void => {
  TestBed.inject(TranslateService).use('en');
};
