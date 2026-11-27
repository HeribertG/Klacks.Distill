// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceProcessingMode } from '../mailboxes/source-processing-mode.type';

export interface CreateSlackAccountRequest {
  readonly displayName: string;
  readonly userToken: string;
  readonly processingMode: SourceProcessingMode;
  readonly notifyPreviewEnabled: boolean;
  readonly includeBotMessages: boolean;
}
