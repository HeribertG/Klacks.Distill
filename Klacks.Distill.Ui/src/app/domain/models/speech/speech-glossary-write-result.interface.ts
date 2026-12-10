// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface SpeechGlossaryWriteResult {
  readonly termErrorKey: string | null;
  readonly mishearingsErrorKey: string | null;
  readonly errorKey: string | null;
  readonly sessionEnded: boolean;
}
