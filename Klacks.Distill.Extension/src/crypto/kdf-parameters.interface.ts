// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KdfParameters {
  algorithm: string;
  iterations: number;
  salt: Uint8Array;
}
