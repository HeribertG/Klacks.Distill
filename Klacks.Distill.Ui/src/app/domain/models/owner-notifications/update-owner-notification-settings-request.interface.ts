// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The body of the save: every field replaces the stored value, except the bot token. Left out (null) it keeps the stored token, an
 * empty text removes the bot with its paired chat, any other text is a new token. The token is sent once and never kept. The address a message links to is not part of the body:
 * left out, the API keeps the stored one.
 */
export interface UpdateOwnerNotificationSettingsRequest {
  readonly telegramEnabled: boolean;
  readonly language: string;
  readonly botToken: string | null;
}
