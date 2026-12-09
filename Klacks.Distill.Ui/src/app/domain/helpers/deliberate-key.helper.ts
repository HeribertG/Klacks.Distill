// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

const DELIBERATE_NAMED_KEYS: readonly string[] = ['Escape', 'Enter'];
const ONE_CHARACTER = 1;

/**
 * Tells a key the owner pressed on purpose from a key that only moves the focus or modifies another key: Escape, Enter and a
 * key that types one character count; Tab, Shift, Control, Alt, Meta, the arrows and a character with Control, Alt or Meta do not
 * (also AltGr, which the browser reports as Control and Alt, so a character typed with AltGr does not count either).
 * @param event - The key event, of which only key and the modifier flags are read
 */
export function isDeliberateKey(event: Pick<KeyboardEvent, 'key' | 'ctrlKey' | 'altKey' | 'metaKey'>): boolean {
  if (DELIBERATE_NAMED_KEYS.includes(event.key)) return true;
  return event.key.length === ONE_CHARACTER && !event.ctrlKey && !event.altKey && !event.metaKey;
}
