// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { lastAttemptFailed, mailboxState } from './mailbox-state.helper';

const account = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'a-1',
  displayName: 'Privat',
  host: 'imap.example.org',
  userName: 'ich@example.org',
  folder: 'INBOX',
  isEnabled: true,
  lastSyncUtc: '2026-11-26T09:00:00Z',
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

const slack = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
  account({ host: 'team.slack.com', userName: 'anna', folder: '', authKind: 'SlackUserToken', kind: 'Slack', ...overrides });

const telegram = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
  account({ host: '', userName: 'Anna (…42)', folder: '', authKind: 'TelegramSession', kind: 'Telegram', processingMode: 'NotifyOnly', aiAllowed: false, ...overrides });

const mastodon = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
  account({ host: 'mastodon.example', userName: 'anna@mastodon.example', folder: '', authKind: 'MastodonToken', kind: 'Mastodon', ...overrides });

const discourse = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
  account({ host: 'forum.example', userName: 'anna', folder: '', authKind: 'DiscourseUserApiKey', kind: 'Discourse', ...overrides });

const hackerNews = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
  account({ host: '', userName: 'pg', folder: '', authKind: 'PublicProfile', kind: 'HackerNews', ...overrides });

describe('mailboxState', () => {
  it('is fine for a mailbox that was read without an error', () => {
    expect(mailboxState(account())).toEqual({ key: 'mailboxes.state.ok', detail: null, needsAttention: false });
  });

  it('asks for a new sign-in first, whatever else is known', () => {
    const state = mailboxState(account({ needsSignIn: true, lastError: 'SomeException', isEnabled: false }));

    expect(state).toEqual({ key: 'mailboxes.state.needs-sign-in', detail: null, needsAttention: true });
  });

  it.each([
    ['SignInRequired', 'last-error.sign-in-required'],
    ['MicrosoftSignInNotConfigured', 'last-error.sign-in-not-configured'],
    ['MicrosoftSignInUnreachable', 'last-error.sign-in-unreachable'],
    ['MicrosoftSignInAppRejected', 'last-error.sign-in-app-rejected'],
  ])('translates the known error value %s without any technical detail', (lastError, key) => {
    expect(mailboxState(account({ lastError }))).toEqual({ key, detail: null, needsAttention: true });
  });

  it.each([
    ['SocketException', 'last-error.server-unreachable'],
    ['TimeoutException', 'last-error.server-unreachable'],
    ['IOException', 'last-error.server-unreachable'],
    ['SslHandshakeException', 'last-error.tls-failed'],
    ['AuthenticationException', 'last-error.login-failed'],
    ['FolderNotFoundException', 'last-error.folder-not-found'],
    ['PrivateNetworkAccessBlockedException', 'last-error.host-not-allowed'],
  ])('says in plain words, as a past pass, what the exception type %s means, without the type name', (lastError, key) => {
    expect(mailboxState(account({ lastError }))).toEqual({ key, detail: null, needsAttention: true });
  });

  it('says plainly that something went wrong for any other error and keeps the type name apart as detail', () => {
    expect(mailboxState(account({ lastError: 'ImapProtocolException' }))).toEqual({
      key: 'last-error.other',
      detail: 'ImapProtocolException',
      needsAttention: true,
    });
  });

  it('does not mistake a name from the prototype chain for a known error value', () => {
    expect(mailboxState(account({ lastError: 'constructor' }))).toEqual({
      key: 'last-error.other',
      detail: 'constructor',
      needsAttention: true,
    });
  });

  it('does not call a switched-off mailbox fine', () => {
    expect(mailboxState(account({ isEnabled: false }))).toEqual({ key: 'mailboxes.state.disabled', detail: null, needsAttention: false });
  });

  it('does not call a mailbox fine that was never read', () => {
    expect(mailboxState(account({ lastSyncUtc: null }))).toEqual({
      key: 'mailboxes.state.not-read-yet',
      detail: null,
      needsAttention: false,
    });
  });

  it('shows an error before the switched-off state', () => {
    expect(mailboxState(account({ isEnabled: false, lastError: 'SignInRequired' })).key).toBe('last-error.sign-in-required');
  });

  describe('a mail that was skipped after three failed passes', () => {
    it('is a warning of the mailbox: its own sentence, no attention mark, not a failed attempt', () => {
      const row = account({ lastError: 'MailSkippedAfterFailedPasses' });

      expect(mailboxState(row)).toEqual({ key: 'last-error.mail-skipped-after-failed-passes', detail: null, needsAttention: false });
      expect(lastAttemptFailed(row)).toBe(false);
    });

    it('does not hide a switched-off mailbox behind the warning', () => {
      expect(mailboxState(account({ lastError: 'MailSkippedAfterFailedPasses', isEnabled: false })).needsAttention).toBe(false);
    });
  });
});

describe('mailboxState of a Telegram account', () => {
  it('is fine for a Telegram account that was read without an error', () => {
    expect(mailboxState(telegram())).toEqual({ key: 'mailboxes.state.ok', detail: null, needsAttention: false });
  });

  it('asks for a new sign-in in Telegram words', () => {
    expect(mailboxState(telegram({ needsSignIn: true }))).toEqual({
      key: 'mailboxes.state.telegram-needs-sign-in',
      detail: null,
      needsAttention: true,
    });
  });

  it.each([
    ['TelegramFloodWait', 'last-error.telegram-flood-wait'],
    ['TelegramTimeLimit', 'last-error.telegram-time-limit'],
    ['TelegramListIncomplete', 'last-error.telegram-list-incomplete'],
  ])('treats %s as a warning, not as a failed attempt', (lastError, key) => {
    const row = telegram({ lastError });

    expect(mailboxState(row)).toEqual({ key, detail: null, needsAttention: false });
    expect(lastAttemptFailed(row)).toBe(false);
  });

  it.each([
    ['SignInRequired', 'last-error.telegram-sign-in-required'],
    ['TelegramUnreachable', 'last-error.telegram-unreachable'],
    ['TelegramMethodRefused', 'last-error.telegram-method-refused'],
  ])('gives %s its own Telegram sentence, never a mail or Microsoft sentence', (lastError, key) => {
    expect(mailboxState(telegram({ lastError }))).toEqual({ key, detail: null, needsAttention: true });
    expect(lastAttemptFailed(telegram({ lastError }))).toBe(true);
  });

  it.each(['NpgsqlException', 'SourcePlatformMismatchException', 'UnsupportedSourceKind'])(
    'gives %s the general sentence with the detail',
    (lastError) => {
      expect(mailboxState(telegram({ lastError }))).toEqual({ key: 'last-error.other', detail: lastError, needsAttention: true });
    },
  );

  it('never reads the Slack or the mail table', () => {
    expect(mailboxState(telegram({ lastError: 'SlackMissingScope' })).key).toBe('last-error.other');
    expect(mailboxState(telegram({ lastError: 'AuthenticationException' })).key).toBe('last-error.other');
  });
});

describe('mailboxState of a Slack account', () => {
  it('is fine for a Slack account that was read without an error', () => {
    expect(mailboxState(slack())).toEqual({ key: 'mailboxes.state.ok', detail: null, needsAttention: false });
  });

  it('asks to renew the key, never for a Microsoft sign-in', () => {
    expect(mailboxState(slack({ needsSignIn: true, lastError: 'SignInRequired' }))).toEqual({
      key: 'mailboxes.state.slack-needs-token',
      detail: null,
      needsAttention: true,
    });
  });

  it.each([
    ['SignInRequired', 'last-error.slack-sign-in-required'],
    ['SlackMissingScope', 'last-error.slack-missing-scope'],
    ['SlackUnavailable', 'last-error.slack-unavailable'],
  ])('says in Slack words what %s means', (lastError, key) => {
    expect(mailboxState(slack({ lastError }))).toEqual({ key, detail: null, needsAttention: true });
  });

  it.each([
    ['SlackRateLimited', 'last-error.slack-rate-limited'],
    ['SlackSearchUnavailable', 'last-error.slack-search-unavailable'],
  ])('shows the warning %s with its own sentence and not as something to fix', (lastError, key) => {
    expect(mailboxState(slack({ lastError }))).toEqual({ key, detail: null, needsAttention: false });
  });

  it('never gives a Slack account a sentence about a mail server: an exception name stays small print', () => {
    expect(mailboxState(slack({ lastError: 'SocketException' }))).toEqual({ key: 'last-error.other', detail: 'SocketException', needsAttention: true });
  });

  it('keeps the Microsoft sentence for a mail account with the same value', () => {
    expect(mailboxState(account({ lastError: 'SignInRequired' })).key).toBe('last-error.sign-in-required');
  });

  it('gives a value it does not know yet, for either kind, the one general sentence with the value as small print', () => {
    expect(mailboxState(slack({ lastError: 'SomeFutureError' }))).toEqual({ key: 'last-error.other', detail: 'SomeFutureError', needsAttention: true });
    expect(mailboxState(account({ lastError: 'SomeFutureError' }))).toEqual({ key: 'last-error.other', detail: 'SomeFutureError', needsAttention: true });
  });
});

describe('lastAttemptFailed', () => {
  it('is false when the last attempt had no error', () => {
    expect(lastAttemptFailed(account())).toBe(false);
    expect(lastAttemptFailed(account({ lastError: '' }))).toBe(false);
  });

  it.each(['SignInRequired', 'SlackMissingScope', 'SlackUnavailable', 'AuthenticationException', 'constructor', 'SomeFutureError'])('is true for the error %s', (lastError) => {
    expect(lastAttemptFailed(slack({ lastError }))).toBe(true);
  });

  it.each(['SlackRateLimited', 'SlackSearchUnavailable'])('is false for the warning %s', (lastError) => {
    expect(lastAttemptFailed(slack({ lastError }))).toBe(false);
  });

  it.each(['TelegramFloodWait', 'TelegramTimeLimit', 'TelegramListIncomplete', 'MailSkippedAfterFailedPasses'])('is false for the warning %s', (lastError) => {
    expect(lastAttemptFailed(account({ lastError }))).toBe(false);
  });

  it.each(['TelegramUnreachable', 'TelegramMethodRefused'])('is true for the error %s', (lastError) => {
    expect(lastAttemptFailed(telegram({ lastError }))).toBe(true);
  });

  it.each(['MastodonRateLimited', 'MastodonTimeLimit'])('is false for the Mastodon warning %s', (lastError) => {
    expect(lastAttemptFailed(mastodon({ lastError }))).toBe(false);
  });

  it.each(['MastodonUnavailable', 'MastodonItemTooLarge', 'SignInRequired'])('is true for the Mastodon error %s', (lastError) => {
    expect(lastAttemptFailed(mastodon({ lastError }))).toBe(true);
  });

});

describe('mailboxState of a Mastodon account', () => {
  it('is fine for an account that was read without an error', () => {
    expect(mailboxState(mastodon())).toEqual({ key: 'mailboxes.state.ok', detail: null, needsAttention: false });
  });

  it('asks for a new key in Mastodon words', () => {
    expect(mailboxState(mastodon({ needsSignIn: true }))).toEqual({ key: 'mailboxes.state.mastodon-needs-token', detail: null, needsAttention: true });
  });

  it.each([
    ['MastodonRateLimited', 'last-error.mastodon-rate-limited'],
    ['MastodonTimeLimit', 'last-error.mastodon-time-limit'],
  ])('shows %s as a warning that needs no attention', (lastError, key) => {
    expect(mailboxState(mastodon({ lastError }))).toEqual({ key, detail: null, needsAttention: false });
  });

  it.each([
    ['SignInRequired', 'last-error.mastodon-sign-in-required'],
    ['MastodonUnavailable', 'last-error.mastodon-unavailable'],
    ['MastodonItemTooLarge', 'last-error.mastodon-item-too-large'],
  ])('shows %s as an error with its own Mastodon sentence, never a mail or Microsoft sentence', (lastError, key) => {
    expect(mailboxState(mastodon({ lastError }))).toEqual({ key, detail: null, needsAttention: true });
  });

  it.each(['SlackMissingScope', 'TelegramUnreachable', 'AuthenticationException', 'SomethingNew'])('gives the foreign value %s the general sentence with the type as small print', (lastError) => {
    expect(mailboxState(mastodon({ lastError }))).toEqual({ key: 'last-error.other', detail: lastError, needsAttention: true });
  });
});

describe('mailboxState for a Hacker News account', () => {
  it.each([
    ['HackerNewsUnavailable', 'last-error.hacker-news-unavailable', true],
    ['HackerNewsUserGone', 'last-error.hacker-news-user-gone', true],
    ['HackerNewsTimeLimit', 'last-error.hacker-news-time-limit', false],
  ])('says in Hacker News words what %s means, and only the time limit is a warning', (lastError, key, needsAttention) => {
    expect(mailboxState(hackerNews({ lastError }))).toEqual({ key, detail: null, needsAttention });
    expect(lastAttemptFailed(hackerNews({ lastError }))).toBe(needsAttention);
  });

  it('never asks for a new sign-in, because a public profile has none', () => {
    expect(mailboxState(hackerNews({ needsSignIn: true }))).toEqual({ key: 'mailboxes.state.ok', detail: null, needsAttention: false });
    expect(mailboxState(hackerNews({ needsSignIn: true, lastError: 'HackerNewsUnavailable' })).key).toBe('last-error.hacker-news-unavailable');
  });

  it('gives a value it does not know the general sentence with the value as detail, never a Slack or mail sentence', () => {
    expect(mailboxState(hackerNews({ lastError: 'SignInRequired' }))).toEqual({ key: 'last-error.other', detail: 'SignInRequired', needsAttention: true });
  });

  it('is never read yet, switched off or fine like every other account', () => {
    expect(mailboxState(hackerNews({ lastSyncUtc: null })).key).toBe('mailboxes.state.not-read-yet');
    expect(mailboxState(hackerNews({ isEnabled: false })).key).toBe('mailboxes.state.disabled');
    expect(mailboxState(hackerNews()).key).toBe('mailboxes.state.ok');
  });
});

describe('mailboxState for a Discourse account', () => {
  it.each([
    ['SignInRequired', 'last-error.discourse-sign-in-required', true],
    ['DiscourseUnavailable', 'last-error.discourse-unavailable', true],
    ['DiscourseRateLimited', 'last-error.discourse-rate-limited', false],
    ['DiscourseTimeLimit', 'last-error.discourse-time-limit', false],
  ])('says in forum words what %s means, and only the rate limit and the time limit are warnings', (lastError, key, needsAttention) => {
    expect(mailboxState(discourse({ lastError }))).toEqual({ key, detail: null, needsAttention });
    expect(lastAttemptFailed(discourse({ lastError }))).toBe(needsAttention);
  });

  it('asks for a new connection with its own sentence when the forum refused the key', () => {
    expect(mailboxState(discourse({ needsSignIn: true }))).toEqual({
      key: 'mailboxes.state.discourse-needs-sign-in',
      detail: null,
      needsAttention: true,
    });
  });

  it('gives a value it does not know the general sentence with the value as detail, never a Mastodon or mail sentence', () => {
    expect(mailboxState(discourse({ lastError: 'MastodonUnavailable' }))).toEqual({
      key: 'last-error.other',
      detail: 'MastodonUnavailable',
      needsAttention: true,
    });
  });

  it('is never read yet, switched off or fine like every other account', () => {
    expect(mailboxState(discourse({ lastSyncUtc: null })).key).toBe('mailboxes.state.not-read-yet');
    expect(mailboxState(discourse({ isEnabled: false })).key).toBe('mailboxes.state.disabled');
    expect(mailboxState(discourse()).key).toBe('mailboxes.state.ok');
  });
});

describe('mailboxState for a Misskey account', () => {
  const misskey = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
    account({ host: 'misskey.example', userName: 'anna', folder: '', authKind: 'MisskeyToken', kind: 'Misskey', ...overrides });

  it.each([
    ['SignInRequired', 'last-error.misskey-sign-in-required', true],
    ['MisskeyUnavailable', 'last-error.misskey-unavailable', true],
    ['MisskeyRateLimited', 'last-error.misskey-rate-limited', false],
    ['MisskeyTimeLimit', 'last-error.misskey-time-limit', false],
  ])('says in server words what %s means, and only the rate limit and the time limit are warnings', (lastError, key, needsAttention) => {
    expect(mailboxState(misskey({ lastError }))).toEqual({ key, detail: null, needsAttention });
    expect(lastAttemptFailed(misskey({ lastError }))).toBe(needsAttention);
  });

  it('asks for a new connection with its own sentence when the server refused the token', () => {
    expect(mailboxState(misskey({ needsSignIn: true }))).toEqual({
      key: 'mailboxes.state.misskey-needs-sign-in',
      detail: null,
      needsAttention: true,
    });
  });

  it('gives a value it does not know the general sentence with the value as detail, never a Discourse or mail sentence', () => {
    expect(mailboxState(misskey({ lastError: 'DiscourseUnavailable' }))).toEqual({
      key: 'last-error.other',
      detail: 'DiscourseUnavailable',
      needsAttention: true,
    });
  });
});

describe('mailboxState for WhatsApp and Signal', () => {
  const linked = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
    account({ host: '', userName: 'Anna', folder: '', authKind: 'LinkedDevice', kind: 'WhatsApp', processingMode: 'NotifyOnly', aiAllowed: false, ...overrides });

  it('asks to link again when the device was removed on the phone', () => {
    expect(mailboxState(linked({ needsSignIn: true, lastError: 'SignInRequired' }))).toEqual({
      key: 'mailboxes.state.linked-device-needs-link',
      detail: null,
      needsAttention: true,
    });
  });

  it.each([
    ['HelperMissing', 'last-error.linked-device-helper-missing'],
    ['HelperRejected', 'last-error.linked-device-helper-rejected'],
    ['HelperCrashing', 'last-error.linked-device-helper-crashing'],
    ['HelperOutdated', 'last-error.linked-device-helper-outdated'],
    ['NetworkTemporaryBan', 'last-error.linked-device-temporary-ban'],
    ['DeviceKeysInUse', 'last-error.linked-device-keys-in-use'],
  ])('names the error %s of a Signal account', (lastError, key) => {
    expect(mailboxState(linked({ kind: 'Signal', lastError })).key).toBe(key);
  });

  it.each([
    ['PrimaryDeviceIdle', 'last-error.linked-device-primary-idle'],
    ['NetworkUnreachable', 'last-error.linked-device-network-unreachable'],
  ])('names the warning %s', (lastError, key) => {
    expect(mailboxState(linked({ lastError })).key).toBe(key);
  });
});
