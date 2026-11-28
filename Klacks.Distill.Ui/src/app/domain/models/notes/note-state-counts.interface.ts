// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface NoteStateCounts {
  readonly open: number;
  readonly steppedBack: number;
  readonly done: number;
  readonly listedAtUtc: string;
  readonly openDigest: string;
  readonly steppedBackDigest: string;
}
