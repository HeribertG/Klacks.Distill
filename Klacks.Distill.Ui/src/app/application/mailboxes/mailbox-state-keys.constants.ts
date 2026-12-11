// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const KNOWN_LAST_ERROR_KEYS: Readonly<Record<string, string>> = {
  SignInRequired: 'last-error.sign-in-required',
  MicrosoftSignInNotConfigured: 'last-error.sign-in-not-configured',
  MicrosoftSignInUnreachable: 'last-error.sign-in-unreachable',
  MicrosoftSignInAppRejected: 'last-error.sign-in-app-rejected',
  SocketException: 'last-error.server-unreachable',
  TimeoutException: 'last-error.server-unreachable',
  IOException: 'last-error.server-unreachable',
  SslHandshakeException: 'last-error.tls-failed',
  AuthenticationException: 'last-error.login-failed',
  FolderNotFoundException: 'last-error.folder-not-found',
  PrivateNetworkAccessBlockedException: 'last-error.host-not-allowed',
};

export const OTHER_LAST_ERROR_KEY = 'last-error.other';
export const NEEDS_SIGN_IN_KEY = 'mailboxes.state.needs-sign-in';
export const DISABLED_KEY = 'mailboxes.state.disabled';
export const NOT_READ_YET_KEY = 'mailboxes.state.not-read-yet';
export const OK_KEY = 'mailboxes.state.ok';

export const SLACK_LAST_ERROR_KEYS: Readonly<Record<string, string>> = {
  SignInRequired: 'last-error.slack-sign-in-required',
  SlackMissingScope: 'last-error.slack-missing-scope',
  SlackUnavailable: 'last-error.slack-unavailable',
};

export const WARNING_LAST_ERROR_KEYS: Readonly<Record<string, string>> = {
  SlackRateLimited: 'last-error.slack-rate-limited',
  SlackSearchUnavailable: 'last-error.slack-search-unavailable',
  TelegramFloodWait: 'last-error.telegram-flood-wait',
  TelegramTimeLimit: 'last-error.telegram-time-limit',
  TelegramListIncomplete: 'last-error.telegram-list-incomplete',
  MastodonRateLimited: 'last-error.mastodon-rate-limited',
  MastodonTimeLimit: 'last-error.mastodon-time-limit',
  HackerNewsTimeLimit: 'last-error.hacker-news-time-limit',
  DiscourseRateLimited: 'last-error.discourse-rate-limited',
  DiscourseTimeLimit: 'last-error.discourse-time-limit',
  MisskeyRateLimited: 'last-error.misskey-rate-limited',
  MisskeyTimeLimit: 'last-error.misskey-time-limit',
  MailSkippedAfterFailedPasses: 'last-error.mail-skipped-after-failed-passes',
  PrimaryDeviceIdle: 'last-error.linked-device-primary-idle',
  NetworkUnreachable: 'last-error.linked-device-network-unreachable',
};

export const SLACK_NEEDS_TOKEN_KEY = 'mailboxes.state.slack-needs-token';

export const TELEGRAM_LAST_ERROR_KEYS: Readonly<Record<string, string>> = {
  SignInRequired: 'last-error.telegram-sign-in-required',
  TelegramUnreachable: 'last-error.telegram-unreachable',
  TelegramMethodRefused: 'last-error.telegram-method-refused',
};

export const TELEGRAM_NEEDS_SIGN_IN_KEY = 'mailboxes.state.telegram-needs-sign-in';

export const MASTODON_LAST_ERROR_KEYS: Readonly<Record<string, string>> = {
  SignInRequired: 'last-error.mastodon-sign-in-required',
  MastodonUnavailable: 'last-error.mastodon-unavailable',
  MastodonItemTooLarge: 'last-error.mastodon-item-too-large',
};

export const MASTODON_NEEDS_TOKEN_KEY = 'mailboxes.state.mastodon-needs-token';

export const HACKER_NEWS_LAST_ERROR_KEYS: Readonly<Record<string, string>> = {
  HackerNewsUnavailable: 'last-error.hacker-news-unavailable',
  HackerNewsUserGone: 'last-error.hacker-news-user-gone',
};

export const DISCOURSE_LAST_ERROR_KEYS: Readonly<Record<string, string>> = {
  SignInRequired: 'last-error.discourse-sign-in-required',
  DiscourseUnavailable: 'last-error.discourse-unavailable',
};

export const DISCOURSE_NEEDS_SIGN_IN_KEY = 'mailboxes.state.discourse-needs-sign-in';

export const MISSKEY_LAST_ERROR_KEYS: Readonly<Record<string, string>> = {
  SignInRequired: 'last-error.misskey-sign-in-required',
  MisskeyUnavailable: 'last-error.misskey-unavailable',
};

export const MISSKEY_NEEDS_SIGN_IN_KEY = 'mailboxes.state.misskey-needs-sign-in';

export const LINKED_DEVICE_LAST_ERROR_KEYS: Readonly<Record<string, string>> = {
  SignInRequired: 'last-error.linked-device-sign-in-required',
  HelperMissing: 'last-error.linked-device-helper-missing',
  HelperRejected: 'last-error.linked-device-helper-rejected',
  HelperCrashing: 'last-error.linked-device-helper-crashing',
  HelperOutdated: 'last-error.linked-device-helper-outdated',
  NetworkTemporaryBan: 'last-error.linked-device-temporary-ban',
  DeviceKeysInUse: 'last-error.linked-device-keys-in-use',
};

export const LINKED_DEVICE_NEEDS_LINK_KEY = 'mailboxes.state.linked-device-needs-link';
