// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Accepts a return URL after sign-in only when it is a path inside the app; anything else (missing, protocol-relative,
 * absolute, with a backslash or a control character, undecodable, or the sign-in and setup pages themselves) leads to
 * the dashboard. The value is checked as given and once more after one round of percent-decoding, so an encoded "//" or
 * "\" does not slip through.
 * @param raw - The returnUrl query parameter
 */
import { DEFAULT_SIGNED_IN_URL, LOGIN_URL, SETUP_URL } from '../constants/app-paths.constants';

const PATH_END = /[?#;]/;
const TRAILING_SLASHES = /\/+$/;
const SECOND_CHARACTER_UNSAFE = /^\/(?:[/\\]|%2f|%5c)/i;
const BACKSLASH = '\\';
const FIRST_PRINTABLE_CODE = 0x20;
const DELETE_CODE = 0x7f;
const ROOT_PATH = '/';

const hasControlCharacterOrBackslash = (value: string): boolean =>
  [...value].some((character) => {
    const code = character.charCodeAt(0);
    return character === BACKSLASH || code < FIRST_PRINTABLE_CODE || code === DELETE_CODE;
  });

const decodeOnce = (value: string): string | null => {
  try {
    return decodeURIComponent(value);
  } catch {
    return null;
  }
};

const isSafeInAppPath = (value: string): boolean =>
  value.startsWith(ROOT_PATH) && !SECOND_CHARACTER_UNSAFE.test(value) && !hasControlCharacterOrBackslash(value);

export function isAuthPageUrl(url: string): boolean {
  const path = url.split(PATH_END)[0].replace(TRAILING_SLASHES, '').toLowerCase();
  return path === LOGIN_URL || path === SETUP_URL;
}

export function safeReturnUrl(raw: string | null | undefined): string {
  if (!raw) return DEFAULT_SIGNED_IN_URL;
  const decoded = decodeOnce(raw);
  if (decoded === null || !isSafeInAppPath(raw) || !isSafeInAppPath(decoded)) return DEFAULT_SIGNED_IN_URL;
  if (isAuthPageUrl(raw) || isAuthPageUrl(decoded)) return DEFAULT_SIGNED_IN_URL;
  return raw;
}
