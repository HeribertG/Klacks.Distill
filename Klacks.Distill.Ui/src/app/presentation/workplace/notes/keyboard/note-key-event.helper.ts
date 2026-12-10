// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the keys of the notes page from a key event. A key with Ctrl, Alt or Meta, or one typed while composing, is never a
 * shortcut (Shift is allowed: "?" needs it on most layouts, and a capital letter counts like the small one). A held key repeats a
 * move between cards, never a command. A letter on a keyboard without Latin letters (Russian, Greek, Arabic …) counts by its
 * place on the keyboard (event.code), so E, R and P work there too. Delete ("Entf") marks done like E, but never with Shift (Shift+Delete
 * cuts text on some systems); Backspace is no shortcut. Esc (plain, also held) is the way back from a command of a card
 * to the card. A held Enter (a repeated key event) is never an activation.
 * @param event - The key event
 */
import { NoteKeyCommand } from '../../../../domain/models/notes/note-key-command.type';
import { NoteNavigation } from './note-navigation.type';
import {
  NOTE_ACTIVATION_KEY,
  NOTE_BACK_TO_CARD_KEY,
  NOTE_COMMAND_KEYS,
  NOTE_NAVIGATION_KEYS,
  NOTE_SHIFT_FREE_COMMAND_KEY,
  NOTE_SHORTCUTS_HELP_KEY,
} from './note-shortcut-keys.constants';

const LATIN_KEY = /^[a-z]$/;
const LETTER_CODE = /^Key([A-Z])$/;

const commandKeyOf = (event: KeyboardEvent): string => {
  const key = event.key.toLowerCase();
  if (key.length !== 1 || LATIN_KEY.test(key)) return key;
  const letter = LETTER_CODE.exec(event.code ?? '');
  return letter ? letter[1].toLowerCase() : key;
};
const isPlain = (event: KeyboardEvent): boolean => !event.ctrlKey && !event.altKey && !event.metaKey && !event.isComposing;

export function noteNavigationOf(event: KeyboardEvent): NoteNavigation | null {
  if (!isPlain(event) || event.shiftKey || !Object.hasOwn(NOTE_NAVIGATION_KEYS, event.key)) return null;
  return NOTE_NAVIGATION_KEYS[event.key];
}

export function noteCommandOf(event: KeyboardEvent): NoteKeyCommand | null {
  const key = commandKeyOf(event);
  if (!isPlain(event) || event.repeat || !Object.hasOwn(NOTE_COMMAND_KEYS, key)) return null;
  if (event.shiftKey && key === NOTE_SHIFT_FREE_COMMAND_KEY) return null;
  return NOTE_COMMAND_KEYS[key];
}

export function isBackToCardKey(event: KeyboardEvent): boolean {
  return isPlain(event) && !event.shiftKey && event.key === NOTE_BACK_TO_CARD_KEY;
}

export function isHeldActivation(event: KeyboardEvent): boolean {
  return event.repeat && event.key === NOTE_ACTIVATION_KEY;
}

export function isShortcutsHelpKey(event: KeyboardEvent): boolean {
  return isPlain(event) && !event.repeat && event.key === NOTE_SHORTCUTS_HELP_KEY;
}
