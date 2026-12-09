// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Joins names into one running list of the given language, with the language's own "and" before the last name (for example
 * "Slack, Signal und Telegram"). An unknown language falls back to the browser's list rules.
 * @param names - The names in their order
 * @param language - The language code of the text the list stands in
 */
export function nameList(names: readonly string[], language: string | undefined): string {
  try {
    return new Intl.ListFormat(language, { style: 'long', type: 'conjunction' }).format(names);
  } catch {
    return new Intl.ListFormat(undefined, { style: 'long', type: 'conjunction' }).format(names);
  }
}
