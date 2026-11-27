// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const KNOWN_LAST_ERROR_KEYS: Readonly<Record<string, string>> = {
  SignInRequired: 'last-error.sign-in-required',
  MicrosoftSignInNotConfigured: 'last-error.sign-in-not-configured',
  MicrosoftSignInUnreachable: 'last-error.sign-in-unreachable',
  SocketException: 'connection-test.kind.server-unreachable',
  TimeoutException: 'connection-test.kind.server-unreachable',
  IOException: 'connection-test.kind.server-unreachable',
  SslHandshakeException: 'connection-test.kind.tls-failed',
  AuthenticationException: 'connection-test.kind.authentication-failed',
  FolderNotFoundException: 'connection-test.kind.folder-not-found',
};

export const OTHER_LAST_ERROR_KEY = 'last-error.other';
export const NEEDS_SIGN_IN_KEY = 'mailboxes.state.needs-sign-in';
export const DISABLED_KEY = 'mailboxes.state.disabled';
export const NOT_READ_YET_KEY = 'mailboxes.state.not-read-yet';
export const OK_KEY = 'mailboxes.state.ok';
