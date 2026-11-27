// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The chat account whose processing mode is changed, with what the API reports for it.
 * @param accountId - Id of the account
 * @param displayName - The name the account row shows (resolved, never empty and never a raw Slack team id)
 * @param mode - The effective processing mode
 * @param notifyPreviewEnabled - The preview switch
 * @param aiAllowed - False when this kind of account may never use AI
 */
import { SourceProcessingMode } from '../../../../domain/models/mailboxes/source-processing-mode.type';

export interface ProcessingModeTarget {
  readonly accountId: string;
  readonly displayName: string;
  readonly mode: SourceProcessingMode;
  readonly notifyPreviewEnabled: boolean;
  readonly aiAllowed: boolean;
}
