// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface SetupRequest {
  readonly password: string;
  readonly setupCode?: string;
}
