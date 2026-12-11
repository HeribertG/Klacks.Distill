// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface PrivateDestinationAddRequest {
  readonly network: string;
  readonly port: number | null;
  readonly note: string | null;
}
