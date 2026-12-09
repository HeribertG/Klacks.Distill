// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isDeliberateKey } from './deliberate-key.helper';

const key = (name: string, modifiers: Partial<Pick<KeyboardEvent, 'ctrlKey' | 'altKey' | 'metaKey'>> = {}): KeyboardEvent =>
  new KeyboardEvent('keydown', { key: name, ...modifiers });

describe('isDeliberateKey', () => {
  it.each(['Escape', 'Enter', 'a', 'Z', '7', ' ', 'ä'])('counts %s as a deliberate key', (name) => {
    expect(isDeliberateKey(key(name))).toBe(true);
  });

  it.each(['Tab', 'Shift', 'Control', 'Alt', 'Meta', 'CapsLock', 'ArrowDown', 'ArrowLeft', 'Home', 'PageDown', 'F6'])(
    'does not count %s, which only moves the focus or modifies another key',
    (name) => {
      expect(isDeliberateKey(key(name))).toBe(false);
    },
  );

  it.each([{ ctrlKey: true }, { altKey: true }, { metaKey: true }])('does not count a character with a modifier (%o)', (modifiers) => {
    expect(isDeliberateKey(key('c', modifiers))).toBe(false);
  });
});
