// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MailOpenLinkState } from './mail-open-link-state.type';
import { SourceAuthKind } from './source-auth-kind.type';
import { SourceKind } from './source-kind.type';
import { SourceProcessingMode } from './source-processing-mode.type';

export interface SourceAccountSummary {
  readonly id: string;
  readonly displayName: string;
  readonly host: string;
  readonly port?: number;
  readonly useSsl?: boolean;
  readonly userName: string;
  readonly folder: string;
  readonly isEnabled: boolean;
  readonly lastSyncUtc: string | null;
  readonly lastError: string | null;
  readonly authKind: SourceAuthKind;
  readonly needsSignIn: boolean;
  readonly kind: SourceKind;
  readonly processingMode: SourceProcessingMode;
  readonly aiAllowed: boolean;
  readonly notifyPreviewEnabled: boolean;
  readonly includeBotMessages: boolean;
  readonly iconKey?: string | null;
  readonly mailOpenLinkState?: MailOpenLinkState;
  readonly stepBackWhenRead?: boolean;
  readonly stepBackWhenAnswered?: boolean;
  readonly mailOpenLinksDeclined?: boolean;
}
