// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isTypingTarget } from './typing-target.helper';

describe('isTypingTarget', () => {
  it.each(['input', 'textarea', 'select'])('is true for a %s', (tag) => {
    expect(isTypingTarget(document.createElement(tag))).toBe(true);
  });

  it('is true inside an editable element and false inside one marked not editable', () => {
    const editable = document.createElement('div');
    editable.setAttribute('contenteditable', 'true');
    const inner = document.createElement('span');
    editable.appendChild(inner);
    const fixed = document.createElement('div');
    fixed.setAttribute('contenteditable', 'false');

    expect(isTypingTarget(inner)).toBe(true);
    expect(isTypingTarget(fixed)).toBe(false);
  });

  it('is false for a card, a button and no target', () => {
    expect(isTypingTarget(document.createElement('article'))).toBe(false);
    expect(isTypingTarget(document.createElement('button'))).toBe(false);
    expect(isTypingTarget(null)).toBe(false);
  });
});
