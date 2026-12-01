// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteStateReason } from '../../../domain/models/notes/note-state-reason.type';
import { MessagePlatform } from '../../../domain/models/shared/message-platform.type';
import { noteStateReasonKey } from './note-state-reason-key.helper';

describe('noteStateReasonKey', () => {
  it.each<[NoteStateReason, string, string]>([
    ['DoneByYou', 'Mail', 'notes.state.reason.done-by-you'],
    ['KeptOpenByYou', 'Slack', 'notes.state.reason.kept-open-by-you'],
    ['GoneFromInbox', 'Mail', 'notes.state.reason.gone-from-inbox'],
    ['HeldByAction', 'Mail', 'notes.state.reason.held-by-action'],
    ['HeldByDeadline', 'Slack', 'notes.state.reason.held-by-deadline'],
    ['ReadInSource', 'Mail', 'notes.state.reason.read-in-mail'],
    ['ReadInSource', 'Slack', 'notes.state.reason.read-in-slack'],
    ['ReadInSource', 'Telegram', 'notes.state.reason.read-in-telegram'],
    ['ReadInSource', 'Mastodon', 'notes.state.reason.read-in-mastodon'],
    ['ReadInSource', 'Reddit', 'notes.state.reason.read-in-source'],
    ['ReadInSource', 'toString', 'notes.state.reason.read-in-source'],
  ])('gives for %s on %s the key %s', (stateReason, platform, key) => {
    expect(noteStateReasonKey({ stateReason, platform: platform as MessagePlatform })).toBe(key);
  });

  it.each<[string | null]>([[null], ['Archived'], ['__proto__']])('gives no badge for %s', (stateReason) => {
    expect(noteStateReasonKey({ stateReason: stateReason as NoteStateReason | null, platform: 'Mail' })).toBeNull();
  });
});
