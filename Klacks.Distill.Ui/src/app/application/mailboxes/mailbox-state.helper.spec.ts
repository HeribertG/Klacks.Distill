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
});
