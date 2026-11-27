// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Writes a whole number with the digit grouping of the chosen language.
 * @param value - The number
 * @param language - Language code of the page, for example de or en
 */
export function formatCount(value: number, language: string): string {
  return new Intl.NumberFormat(language).format(value);
}
