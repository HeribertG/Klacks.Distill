// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The lower-case primary part of a language tag: "en-GB" and "EN-gb" both give "en", an empty tag gives "".
 * @param tag - A language tag such as the browser language or the stored note language
 */
const LANGUAGE_TAG_SEPARATOR = '-';

export function primaryLanguageSubtag(tag: string): string {
  return tag.toLowerCase().split(LANGUAGE_TAG_SEPARATOR)[0];
}
