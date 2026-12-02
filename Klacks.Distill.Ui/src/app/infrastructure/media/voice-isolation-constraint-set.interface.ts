// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface VoiceIsolationConstraintSet extends MediaTrackConstraintSet {
  readonly voiceIsolation?: ConstrainBoolean;
}
