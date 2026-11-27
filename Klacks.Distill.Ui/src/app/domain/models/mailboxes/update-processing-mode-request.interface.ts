// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceProcessingMode } from './source-processing-mode.type';

export interface UpdateProcessingModeRequest {
  readonly mode: SourceProcessingMode;
  readonly notifyPreviewEnabled: boolean;
  readonly includeBotMessages?: boolean;
}
