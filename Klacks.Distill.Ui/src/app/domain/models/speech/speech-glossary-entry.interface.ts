// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface SpeechGlossaryEntry {
  readonly id: string;
  readonly term: string;
  readonly mishearings: readonly string[];
}
