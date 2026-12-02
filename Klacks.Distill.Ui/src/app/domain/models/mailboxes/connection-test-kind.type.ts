// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type ConnectionTestKind =
  | 'Connected'
  | 'AuthenticationFailed'
  | 'ServerUnreachable'
  | 'TlsFailed'
  | 'FolderNotFound'
  | 'Failed'
  | 'SignInRequired'
  | 'SignInNotConfigured'
  | 'SignInServiceUnreachable'
  | 'SlackMissingScope'
  | 'SlackRateLimited'
  | 'TelegramFloodWait'
  | 'TelegramUnreachable'
  | 'MastodonMissingScope'
  | 'MastodonRateLimited'
  | 'HackerNewsUserNotFound'
  | 'DiscourseRateLimited';
