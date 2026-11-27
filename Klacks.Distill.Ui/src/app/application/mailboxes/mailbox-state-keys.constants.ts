// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const KNOWN_LAST_ERROR_KEYS: Readonly<Record<string, string>> = {
  SignInRequired: 'last-error.sign-in-required',
  MicrosoftSignInNotConfigured: 'last-error.sign-in-not-configured',
  MicrosoftSignInUnreachable: 'last-error.sign-in-unreachable',
  SocketException: 'last-error.server-unreachable',
  TimeoutException: 'last-error.server-unreachable',
  IOException: 'last-error.server-unreachable',
  SslHandshakeException: 'last-error.tls-failed',
  AuthenticationException: 'last-error.login-failed',
  FolderNotFoundException: 'last-error.folder-not-found',
};

export const OTHER_LAST_ERROR_KEY = 'last-error.other';
export const NEEDS_SIGN_IN_KEY = 'mailboxes.state.needs-sign-in';
export const DISABLED_KEY = 'mailboxes.state.disabled';
export const NOT_READ_YET_KEY = 'mailboxes.state.not-read-yet';
export const OK_KEY = 'mailboxes.state.ok';
