// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface ChangeMailboxConnectionRequest {
  readonly host: string;
  readonly port: number;
  readonly useSsl: boolean;
  readonly userName: string;
  readonly password: string | null;
}
