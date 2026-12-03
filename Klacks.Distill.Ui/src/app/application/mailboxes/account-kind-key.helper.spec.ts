// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { accountKindKey } from './account-kind-key.helper';

const account = (overrides: Partial<SourceAccountSummary>): SourceAccountSummary => ({
  id: 'a-1',
  displayName: 'Privat',
  host: 'imap.example.org',
  userName: 'ich@example.org',
  folder: 'INBOX',
  isEnabled: true,
  lastSyncUtc: null,
  lastError: null,
  authKind: 'Password',
  needsSignIn: false,
  kind: 'Imap',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  ...overrides,
});

describe('accountKindKey', () => {
  it('names a password mailbox, a Microsoft mailbox and a Slack account', () => {
    expect(accountKindKey(account({}))).toBe('mailboxes.sign-in.password');
    expect(accountKindKey(account({ authKind: 'MicrosoftOAuth' }))).toBe('mailboxes.sign-in.microsoft');
    expect(accountKindKey(account({ kind: 'Slack', authKind: 'SlackUserToken' }))).toBe('mailboxes.kind.slack');
  });

  it('names a Telegram account', () => {
    expect(accountKindKey(account({ kind: 'Telegram', authKind: 'TelegramSession' }))).toBe('mailboxes.kind.telegram');
  });

  it('names a Mastodon account, whatever its sign-in kind says', () => {
    expect(accountKindKey(account({ kind: 'Mastodon', authKind: 'MastodonToken' }))).toBe('mailboxes.kind.mastodon');
    expect(accountKindKey(account({ kind: 'Mastodon', authKind: 'Password' }))).toBe('mailboxes.kind.mastodon');
  });

  it('names a Hacker News account, whatever its sign-in kind says', () => {
    expect(accountKindKey(account({ kind: 'HackerNews', authKind: 'PublicProfile' }))).toBe('mailboxes.kind.hacker-news');
    expect(accountKindKey(account({ kind: 'HackerNews', authKind: 'Password' }))).toBe('mailboxes.kind.hacker-news');
  });

  it('names a Discourse account, whatever its sign-in kind says', () => {
    expect(accountKindKey(account({ kind: 'Discourse', authKind: 'DiscourseUserApiKey' }))).toBe('mailboxes.kind.discourse');
    expect(accountKindKey(account({ kind: 'Discourse', authKind: 'Password' }))).toBe('mailboxes.kind.discourse');
  });

  it('names a Misskey account, whatever its sign-in kind says', () => {
    expect(accountKindKey(account({ kind: 'Misskey', authKind: 'MisskeyToken' }))).toBe('mailboxes.kind.misskey');
    expect(accountKindKey(account({ kind: 'Misskey', authKind: 'Password' }))).toBe('mailboxes.kind.misskey');
  });

  it.each(['Teams', 'toString', ''])('names a kind it does not know (%j) neutrally, whatever its sign-in', (kind) => {
    expect(accountKindKey(account({ kind: kind as SourceAccountSummary['kind'], authKind: 'MicrosoftOAuth' }))).toBe('mailboxes.kind.unknown');
    expect(accountKindKey(account({ kind: kind as SourceAccountSummary['kind'] }))).toBe('mailboxes.kind.unknown');
  });
});
