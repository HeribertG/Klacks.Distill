// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { nameList } from './name-list.helper';

describe('nameList', () => {
  it('joins names with the "and" of the language', () => {
    expect(nameList(['Slack', 'Signal'], 'de')).toBe('Slack und Signal');
    expect(nameList(['Slack', 'Signal', 'Telegram'], 'en')).toBe('Slack, Signal, and Telegram');
    expect(nameList(['Slack', 'Signal'], 'fr')).toBe('Slack et Signal');
    expect(nameList(['Slack', 'Signal'], 'it')).toBe('Slack e Signal');
  });

  it('leaves a single name as it is and an empty list empty', () => {
    expect(nameList(['Slack'], 'de')).toBe('Slack');
    expect(nameList([], 'de')).toBe('');
  });

  it('falls back to the browser rules for a language code that is not valid', () => {
    expect(nameList(['Slack'], '!!')).toBe('Slack');
  });
});
