// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { mailboxState } from './mailbox-state.helper';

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
  ...overrides,
});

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
