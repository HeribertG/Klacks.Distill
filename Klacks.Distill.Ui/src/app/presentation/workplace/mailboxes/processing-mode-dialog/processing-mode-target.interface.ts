// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The chat account whose processing mode is changed, with what the API reports for it.
 * @param accountId - Id of the account
 * @param displayName - The name the account row shows (resolved, never empty and never a raw Slack team id)
 * @param kind - The kind of account; a chat account (Slack, Telegram or Mastodon) offers the switch for messages from bots and apps
 * @param mode - The effective processing mode
 * @param notifyPreviewEnabled - The preview switch
 * @param includeBotMessages - The switch for messages from bots and apps
 * @param aiAllowed - False when this kind of account may never use AI
 */
import { SourceKind } from '../../../../domain/models/mailboxes/source-kind.type';
import { SourceProcessingMode } from '../../../../domain/models/mailboxes/source-processing-mode.type';

export interface ProcessingModeTarget {
  readonly accountId: string;
  readonly displayName: string;
  readonly kind: SourceKind;
  readonly mode: SourceProcessingMode;
  readonly notifyPreviewEnabled: boolean;
  readonly includeBotMessages: boolean;
  readonly aiAllowed: boolean;
}
