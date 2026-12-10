// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isShortcutsHelpKey, noteCommandOf, noteNavigationOf } from './note-key-event.helper';

const key = (init: KeyboardEventInit): KeyboardEvent => new KeyboardEvent('keydown', init);

describe('note key events', () => {
  it('reads the moves, also on a held key, but not with a modifier or Shift', () => {
    expect(['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Home', 'End'].map((name) => noteNavigationOf(key({ key: name })))).toEqual([
      'previous',
      'next',
      'up',
      'down',
      'first',
      'last',
    ]);
    expect(noteNavigationOf(key({ key: 'ArrowDown', repeat: true }))).toBe('down');
    expect(noteNavigationOf(key({ key: 'ArrowDown', ctrlKey: true }))).toBeNull();
    expect(noteNavigationOf(key({ key: 'ArrowDown', altKey: true }))).toBeNull();
    expect(noteNavigationOf(key({ key: 'ArrowDown', metaKey: true }))).toBeNull();
    expect(noteNavigationOf(key({ key: 'ArrowDown', shiftKey: true }))).toBeNull();
    expect(noteNavigationOf(key({ key: 'x' }))).toBeNull();
  });

  it('reads the commands in both cases, but not on a held key, with a modifier or while composing', () => {
    expect(['Enter', 'e', 'E', 'r', 'R', 'p', 'P'].map((name) => noteCommandOf(key({ key: name })))).toEqual(['open', 'done', 'done', 'reopen', 'reopen', 'pin', 'pin']);
    expect(noteCommandOf(key({ key: 'e', repeat: true }))).toBeNull();
    expect(noteCommandOf(key({ key: 'e', ctrlKey: true }))).toBeNull();
    expect(noteCommandOf(key({ key: 'p', altKey: true }))).toBeNull();
    expect(noteCommandOf(key({ key: 'r', metaKey: true }))).toBeNull();
    expect(noteCommandOf(key({ key: 'e', isComposing: true }))).toBeNull();
    expect(noteCommandOf(key({ key: 'constructor' }))).toBeNull();
  });

  it('reads Delete as done like E, but not Backspace, a held Delete, Delete with Shift or with a modifier', () => {
    expect(noteCommandOf(key({ key: 'Delete' }))).toBe('done');
    expect(noteCommandOf(key({ key: 'Backspace' }))).toBeNull();
    expect(noteCommandOf(key({ key: 'Delete', repeat: true }))).toBeNull();
    expect(noteCommandOf(key({ key: 'Delete', shiftKey: true }))).toBeNull();
    expect(noteCommandOf(key({ key: 'Delete', ctrlKey: true }))).toBeNull();
    expect(noteCommandOf(key({ key: 'Delete', altKey: true }))).toBeNull();
    expect(noteCommandOf(key({ key: 'Delete', metaKey: true }))).toBeNull();
  });

  it('reads E, R and P by their place on a keyboard without Latin letters, and keeps the letter of a Latin layout', () => {
    expect([noteCommandOf(key({ key: 'у', code: 'KeyE' })), noteCommandOf(key({ key: 'к', code: 'KeyR' })), noteCommandOf(key({ key: 'з', code: 'KeyP' }))]).toEqual(['done', 'reopen', 'pin']);
    expect(noteCommandOf(key({ key: 'x', code: 'KeyE' }))).toBeNull();
  });

  it('reads the question mark, also typed with Shift, but not with Ctrl, Alt or Meta', () => {
    expect(isShortcutsHelpKey(key({ key: '?', shiftKey: true }))).toBe(true);
    expect(isShortcutsHelpKey(key({ key: '?', ctrlKey: true }))).toBe(false);
    expect(isShortcutsHelpKey(key({ key: '?', altKey: true }))).toBe(false);
    expect(isShortcutsHelpKey(key({ key: '/' }))).toBe(false);
  });
});
