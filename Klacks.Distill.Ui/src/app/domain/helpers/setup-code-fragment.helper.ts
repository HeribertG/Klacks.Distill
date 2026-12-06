// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the setup code from the fragment of the setup link (/setup#code=XXXX-XXXX-XXXX-XXXX). Only characters of the code alphabet
 * (any letter case) and the separator, at most SETUP_CODE_MAX_LENGTH of them, count as a code; anything else gives null.
 * @param hash - The fragment as location.hash gives it, with or without the leading '#'
 */
import {
  SETUP_CODE_ALPHABET,
  SETUP_CODE_FRAGMENT_KEY,
  SETUP_CODE_MAX_LENGTH,
  SETUP_CODE_SEPARATOR,
} from '../constants/setup-code.constants';

const HASH_PREFIX = '#';

export function setupCodeFromFragment(hash: string): string | null {
  const fragment = hash.startsWith(HASH_PREFIX) ? hash.slice(HASH_PREFIX.length) : hash;
  const code = new URLSearchParams(fragment).get(SETUP_CODE_FRAGMENT_KEY)?.toUpperCase() ?? '';
  if (code === '' || code.length > SETUP_CODE_MAX_LENGTH) return null;
  const allowed = SETUP_CODE_ALPHABET + SETUP_CODE_SEPARATOR;
  return [...code].every((character) => allowed.includes(character)) ? code : null;
}
