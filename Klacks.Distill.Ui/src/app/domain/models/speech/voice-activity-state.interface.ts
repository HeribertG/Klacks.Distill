// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface VoiceActivityState {
  readonly heard: boolean;
  readonly speechMs: number;
  readonly silentMs: number;
}
