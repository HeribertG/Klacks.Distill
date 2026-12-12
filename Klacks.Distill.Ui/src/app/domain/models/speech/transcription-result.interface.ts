// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface TranscriptionResult {
  readonly text: string;
  readonly beforeCleanup?: string;
}
