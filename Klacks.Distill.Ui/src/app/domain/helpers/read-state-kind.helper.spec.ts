// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceKind } from '../models/mailboxes/source-kind.type';
import { asksReadState } from './read-state-kind.helper';

describe('asksReadState', () => {
  it.each<SourceKind>(['Imap', 'Slack', 'Telegram'])('is true for %s', (kind) => {
    expect(asksReadState(kind)).toBe(true);
  });

  it.each<SourceKind>(['WhatsApp', 'Signal', 'Mastodon', 'HackerNews', 'Discourse', 'Misskey'])('is false for %s', (kind) => {
    expect(asksReadState(kind)).toBe(false);
  });

  it('is false without a kind', () => {
    expect(asksReadState(null)).toBe(false);
    expect(asksReadState(undefined)).toBe(false);
  });
});
