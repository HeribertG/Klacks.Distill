// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceProcessingMode } from '../mailboxes/source-processing-mode.type';

export interface CreateHackerNewsAccountRequest {
  readonly userName: string;
  readonly displayName?: string;
  readonly processingMode: SourceProcessingMode;
  readonly notifyPreviewEnabled: boolean;
}
