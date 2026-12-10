// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteAction } from '../../../../domain/models/notes/note-action.type';
import { NoteKeyCommand } from '../../../../domain/models/notes/note-key-command.type';
import { NoteNavigation } from './note-navigation.type';
import { NoteShortcutRow } from './note-shortcut-row.interface';

export const NOTE_NAVIGATION_KEYS: Readonly<Record<string, NoteNavigation>> = {
  ArrowLeft: 'previous',
  ArrowRight: 'next',
  ArrowUp: 'up',
  ArrowDown: 'down',
  Home: 'first',
  End: 'last',
};

export const NOTE_COMMAND_KEYS: Readonly<Record<string, NoteKeyCommand>> = {
  enter: 'open',
  e: 'done',
  delete: 'done',
  r: 'reopen',
  p: 'pin',
};

export const NOTE_OPEN_COMMAND = 'open' satisfies NoteKeyCommand;
export const NOTE_SHORTCUTS_HELP_KEY = '?';
export const NOTE_BACK_TO_CARD_KEY = 'Escape';
export const NOTE_ACTIVATION_KEY = 'Enter';
export const NOTE_SHIFT_FREE_COMMAND_KEY = 'delete';
export const NOTE_CARD_KEY_SHORTCUTS = 'Enter E Delete R P';

export const NOTE_ACTION_SHORTCUT_KEYS: Readonly<Record<NoteAction, string>> = {
  done: 'E Delete',
  reopen: 'R',
  'keep-open': 'P',
  release: 'P',
};

export const NOTE_SHORTCUTS_DIALOG_TITLE_ID = 'note-shortcuts-title';

export const NOTE_SHORTCUT_ROWS: readonly NoteShortcutRow[] = [
  { keysKey: 'notes.shortcuts.keys.left-right', textKey: 'notes.shortcuts.text.left-right' },
  { keysKey: 'notes.shortcuts.keys.up-down', textKey: 'notes.shortcuts.text.up-down' },
  { keysKey: 'notes.shortcuts.keys.home-end', textKey: 'notes.shortcuts.text.home-end' },
  { keysKey: 'notes.shortcuts.keys.enter', textKey: 'notes.shortcuts.text.enter' },
  { keysKey: 'notes.shortcuts.keys.back', textKey: 'notes.shortcuts.text.back' },
  { keysKey: 'notes.shortcuts.keys.done', textKey: 'notes.shortcuts.text.done' },
  { keysKey: 'notes.shortcuts.keys.reopen', textKey: 'notes.shortcuts.text.reopen' },
  { keysKey: 'notes.shortcuts.keys.pin', textKey: 'notes.shortcuts.text.pin' },
  { keysKey: 'notes.shortcuts.keys.help', textKey: 'notes.shortcuts.text.help' },
];
