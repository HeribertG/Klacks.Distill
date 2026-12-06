// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the setup code from the fragment of the setup link (/setup#code=XXXX-XXXX-XXXX-XXXX). hasSetupCodeFragment tells whether the
 * fragment names a code at all (then it has to leave the address, valid or not); setupCodeFromFragment gives the code only when it has
 * exactly the shape the API makes: SETUP_CODE_LENGTH characters of the code alphabet (any letter case) once the separators are left
 * out, at most SETUP_CODE_MAX_LENGTH characters in all; anything else gives null.
 * @param hash - The fragment as location.hash gives it, with or without the leading '#'
 */
import {
  SETUP_CODE_ALPHABET,
  SETUP_CODE_FRAGMENT_KEY,
  SETUP_CODE_LENGTH,
  SETUP_CODE_MAX_LENGTH,
  SETUP_CODE_SEPARATOR,
} from '../constants/setup-code.constants';

const HASH_PREFIX = '#';

const fragmentParameters = (hash: string): URLSearchParams =>
  new URLSearchParams(hash.startsWith(HASH_PREFIX) ? hash.slice(HASH_PREFIX.length) : hash);

export function hasSetupCodeFragment(hash: string): boolean {
  return fragmentParameters(hash).has(SETUP_CODE_FRAGMENT_KEY);
}

export function setupCodeFromFragment(hash: string): string | null {
  const code = fragmentParameters(hash).get(SETUP_CODE_FRAGMENT_KEY)?.toUpperCase() ?? '';
  if (code.length > SETUP_CODE_MAX_LENGTH) return null;
  const compact = code.split(SETUP_CODE_SEPARATOR).join('');
  if (compact.length !== SETUP_CODE_LENGTH) return null;
  return [...compact].every((character) => SETUP_CODE_ALPHABET.includes(character)) ? code : null;
}
