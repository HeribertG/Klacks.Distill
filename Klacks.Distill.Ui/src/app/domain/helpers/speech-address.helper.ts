// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The address of Klacks.Stt the way the server stores it: trimmed, with one trailing slash (an empty text stays empty).
 * sameSpeechAddress compares a typed address with the stored one after that normalising, so "http://127.0.0.1:8099" and
 * "http://127.0.0.1:8099/" are the same address and a blank field equals "no address stored".
 * @param value - The address as typed or stored
 * @param typed - The address as typed
 * @param stored - The address stored today; null when there is none
 */
const PATH_SLASH = '/';

export function normalizeSpeechAddress(value: string): string {
  const text = value.trim();
  return text === '' || text.endsWith(PATH_SLASH) ? text : text + PATH_SLASH;
}

export function sameSpeechAddress(typed: string, stored: string | null): boolean {
  return normalizeSpeechAddress(typed) === normalizeSpeechAddress(stored ?? '');
}
