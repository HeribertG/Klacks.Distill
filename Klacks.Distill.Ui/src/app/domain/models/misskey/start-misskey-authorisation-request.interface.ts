// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceProcessingMode } from '../mailboxes/source-processing-mode.type';

export interface StartMisskeyAuthorisationRequest {
  readonly server: string;
  readonly displayName?: string;
  readonly processingMode: SourceProcessingMode;
  readonly notifyPreviewEnabled: boolean;
}
