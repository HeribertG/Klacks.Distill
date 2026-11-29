// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface AudioRecording {
  readonly samples: Float32Array<ArrayBuffer>;
  readonly sampleRate: number;
}
