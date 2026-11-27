// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { UiLanguage } from '../models/preferences/ui-language.type';

export const CORE_LANGUAGES: readonly UiLanguage[] = ['de', 'en', 'fr', 'it'];
export const DEFAULT_LANGUAGE: UiLanguage = 'en';
export const LANGUAGE_DISPLAY_NAMES: Readonly<Record<UiLanguage, string>> = {
  de: 'Deutsch',
  en: 'English',
  fr: 'Français',
  it: 'Italiano',
};
