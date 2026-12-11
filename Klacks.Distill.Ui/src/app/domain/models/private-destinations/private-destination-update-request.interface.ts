// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface PrivateDestinationUpdateRequest {
  readonly port: number | null;
  readonly note: string | null;
}
