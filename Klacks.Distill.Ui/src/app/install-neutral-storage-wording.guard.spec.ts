// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the texts that say where Distill keeps data: Distill runs on the owner's PC or on a server, so these texts say "in
 * Distill" or "in its own database", never "on your PC", in every core language.
 */
import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { CORE_LANGUAGES } from './domain/constants/ui-languages.constants';

const I18N_FOLDER = join(resolve(dirname(fileURLToPath(import.meta.url)), '..', '..'), 'src', 'assets', 'i18n');
const STORAGE_KEYS: readonly string[] = [
  'processing-mode.preview-hint-telegram',
  'telegram-sign-in.intro.preview',
  'telegram-sign-in.intro.session',
];
const DEVICE_WORDS = /\b(?:PC|Rechner|Computer|ordinateur|computer)\b/;

describe('texts about where Distill keeps data fit a PC and a server', () => {
  it.each([...CORE_LANGUAGES])('names no PC in %s', (language) => {
    const catalogue = JSON.parse(readFileSync(join(I18N_FOLDER, `${language}.json`), 'utf8')) as Record<string, string>;

    for (const key of STORAGE_KEYS) {
      expect(catalogue[key], key).toBeTruthy();
      expect(DEVICE_WORDS.test(catalogue[key]), `${language}: ${key}`).toBe(false);
    }
  });
});
