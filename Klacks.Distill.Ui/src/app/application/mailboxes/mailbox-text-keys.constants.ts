// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';
import { ConnectionTestKind } from '../../domain/models/mailboxes/connection-test-kind.type';

export const CONNECTION_TEST_KEYS: Readonly<Record<ConnectionTestKind, string>> = {
  Connected: 'connection-test.kind.connected',
  AuthenticationFailed: 'connection-test.kind.authentication-failed',
  ServerUnreachable: 'connection-test.kind.server-unreachable',
  TlsFailed: 'connection-test.kind.tls-failed',
  FolderNotFound: 'connection-test.kind.folder-not-found',
  Failed: 'connection-test.kind.failed',
  SignInRequired: 'connection-test.kind.sign-in-required',
  SignInNotConfigured: 'connection-test.kind.sign-in-not-configured',
  SignInServiceUnreachable: 'connection-test.kind.sign-in-service-unreachable',
  SignInAppRejected: 'connection-test.kind.sign-in-app-rejected',
  SignInHalted: 'connection-test.kind.sign-in-halted',
  HostNotAllowed: 'connection-test.kind.host-not-allowed',
  SlackMissingScope: 'connection-test.kind.slack-missing-scope',
  SlackRateLimited: 'connection-test.kind.slack-rate-limited',
  TelegramFloodWait: 'connection-test.kind.telegram-flood-wait',
  TelegramUnreachable: 'connection-test.kind.telegram-unreachable',
  MastodonMissingScope: 'connection-test.kind.mastodon-missing-scope',
  MastodonRateLimited: 'connection-test.kind.mastodon-rate-limited',
  HackerNewsUserNotFound: 'connection-test.kind.hacker-news-user-not-found',
  DiscourseRateLimited: 'connection-test.kind.discourse-rate-limited',
  MisskeyRateLimited: 'connection-test.kind.misskey-rate-limited',
  MisskeyChatUnavailable: 'connection-test.kind.misskey-chat-unavailable',
  HelperMissing: 'connection-test.kind.linked-device-helper-missing',
  HelperRejected: 'connection-test.kind.linked-device-helper-rejected',
  HelperOutdated: 'connection-test.kind.linked-device-helper-outdated',
  HelperCrashing: 'connection-test.kind.linked-device-helper-crashing',
  NetworkUnreachable: 'connection-test.kind.linked-device-network-unreachable',
  NetworkTemporaryBan: 'connection-test.kind.linked-device-temporary-ban',
  DeviceKeysInUse: 'connection-test.kind.linked-device-keys-in-use',
};

export const SLACK_CONNECTION_TEST_KEYS: Readonly<Partial<Record<ConnectionTestKind, string>>> = {
  Connected: 'connection-test.kind.slack-connected',
  SignInRequired: 'connection-test.kind.slack-sign-in-required',
  Failed: 'connection-test.kind.slack-failed',
};

export const TELEGRAM_CONNECTION_TEST_KEYS: Readonly<Partial<Record<ConnectionTestKind, string>>> = {
  Connected: 'connection-test.kind.telegram-connected',
  Failed: 'connection-test.kind.telegram-failed',
  SignInRequired: 'connection-test.kind.telegram-sign-in-required',
  TelegramFloodWait: 'connection-test.kind.telegram-flood-wait',
  TelegramUnreachable: 'connection-test.kind.telegram-unreachable',
};

export const MASTODON_CONNECTION_TEST_KEYS: Readonly<Partial<Record<ConnectionTestKind, string>>> = {
  Connected: 'connection-test.kind.mastodon-connected',
  Failed: 'connection-test.kind.mastodon-failed',
  SignInRequired: 'connection-test.kind.mastodon-sign-in-required',
  MastodonMissingScope: 'connection-test.kind.mastodon-missing-scope',
  MastodonRateLimited: 'connection-test.kind.mastodon-rate-limited',
};

export const HACKER_NEWS_CONNECTION_TEST_KEYS: Readonly<Partial<Record<ConnectionTestKind, string>>> = {
  Connected: 'connection-test.kind.hacker-news-connected',
  HackerNewsUserNotFound: 'connection-test.kind.hacker-news-user-not-found',
  Failed: 'connection-test.kind.hacker-news-failed',
};

export const DISCOURSE_CONNECTION_TEST_KEYS: Readonly<Partial<Record<ConnectionTestKind, string>>> = {
  Connected: 'connection-test.kind.discourse-connected',
  Failed: 'connection-test.kind.discourse-failed',
  SignInRequired: 'connection-test.kind.discourse-sign-in-required',
  DiscourseRateLimited: 'connection-test.kind.discourse-rate-limited',
};

export const MISSKEY_CONNECTION_TEST_KEYS: Readonly<Partial<Record<ConnectionTestKind, string>>> = {
  Connected: 'connection-test.kind.misskey-connected',
  Failed: 'connection-test.kind.misskey-failed',
  SignInRequired: 'connection-test.kind.misskey-sign-in-required',
  MisskeyRateLimited: 'connection-test.kind.misskey-rate-limited',
  MisskeyChatUnavailable: 'connection-test.kind.misskey-chat-unavailable',
};

export const MISSKEY_CHAT_UNAVAILABLE_KIND: ConnectionTestKind = 'MisskeyChatUnavailable';

export const LINKED_DEVICE_CONNECTION_TEST_KEYS: Readonly<Partial<Record<ConnectionTestKind, string>>> = {
  Connected: 'connection-test.kind.linked-device-connected',
  Failed: 'connection-test.kind.linked-device-failed',
  SignInRequired: 'connection-test.kind.linked-device-sign-in-required',
  HelperMissing: 'connection-test.kind.linked-device-helper-missing',
  HelperRejected: 'connection-test.kind.linked-device-helper-rejected',
  HelperOutdated: 'connection-test.kind.linked-device-helper-outdated',
  HelperCrashing: 'connection-test.kind.linked-device-helper-crashing',
  NetworkUnreachable: 'connection-test.kind.linked-device-network-unreachable',
  NetworkTemporaryBan: 'connection-test.kind.linked-device-temporary-ban',
  DeviceKeysInUse: 'connection-test.kind.linked-device-keys-in-use',
};

export const LINKED_DEVICE_TEST_FALLBACK_KEY = 'connection-test.kind.linked-device-failed';
export const DISCOURSE_TEST_FALLBACK_KEY = 'connection-test.kind.discourse-failed';
export const MISSKEY_TEST_FALLBACK_KEY = 'connection-test.kind.misskey-failed';
export const HACKER_NEWS_TEST_FALLBACK_KEY = 'connection-test.kind.hacker-news-failed';
export const MASTODON_TEST_FALLBACK_KEY = 'connection-test.kind.mastodon-failed';
export const TELEGRAM_TEST_FALLBACK_KEY = 'connection-test.kind.telegram-failed';
export const REMOTE_LOGOUT_FAILED_KEY = 'mailboxes.delete.remote-logout-failed';
export const LINKED_DEVICE_REMOTE_LOGOUT_FAILED_KEY = 'mailboxes.delete.remote-logout-failed-linked-device';
export const CONNECTED_WITHOUT_COUNT_KEY = 'connection-test.kind.connected-no-count';
export const UNKNOWN_KIND_KEY = 'connection-test.kind.failed';
export const UNKNOWN_ACCOUNT_KIND_KEY = 'connection-test.kind.unknown-account';
export const MAILBOX_GONE_KEY = 'mailboxes.error.gone';

export const TEST_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
};

export const DELETE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
};

export const MAILBOX_PASSWORD_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'mailbox-password.error.invalid',
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
  [HttpStatus.CONFLICT]: 'mailbox-password.error.microsoft',
};

export const MAILBOX_CONNECTION_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'mailbox-connection.error.invalid',
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
  [HttpStatus.CONFLICT]: 'mailbox-connection.error.not-password',
  [HttpStatus.UNPROCESSABLE_ENTITY]: 'mailbox-connection.error.duplicate',
};

export const PROPOSAL_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'mailbox-add.error.address',
};

export const MAILBOX_DUPLICATE_KEY = 'mailbox-add.error.duplicate';

export const CREATE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'mailbox-add.error.invalid',
  [HttpStatus.UNPROCESSABLE_ENTITY]: MAILBOX_DUPLICATE_KEY,
};

export const SWITCH_NOT_READY_KEY = 'mailboxes.switch-microsoft.not-ready';
export const SWITCH_CHECK_FAILED_KEY = 'mailboxes.switch-microsoft.check-failed';

export const ACCOUNT_APPEARANCE_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'account-appearance.error.invalid',
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
};

export const STEP_BACK_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
};

export const OPEN_LINKS_DECLINED_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
};
