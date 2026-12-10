// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Picks the text key of a count by the plural rules of the language (Intl.PluralRules): the singular key when the rules say "one",
 * else the plural key. So French also takes the singular for 0, German, English and Italian only for 1. A language the browser
 * does not know falls back to the rules of the browser's default.
 * @param keys - The full text keys of the singular and the plural form
 * @param count - The number the text names
 * @param language - The UI language
 */
import { PluralKeys } from '../models/shared/plural-keys.interface';

const SINGULAR_CATEGORY = 'one';

export function pluralKey(keys: PluralKeys, count: number, language: string): string {
  return new Intl.PluralRules(language).select(count) === SINGULAR_CATEGORY ? keys.one : keys.other;
}
