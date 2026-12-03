// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The body of the save: every field replaces the stored value, except the bot token. Left out (null) it keeps the stored token, an
 * empty text removes the bot with its paired chat, any other text is a new token. The token is sent once and never kept.
 */
export interface UpdateOwnerNotificationSettingsRequest {
  readonly telegramEnabled: boolean;
  readonly language: string;
  readonly linkBaseUrl: string | null;
  readonly botToken: string | null;
}
