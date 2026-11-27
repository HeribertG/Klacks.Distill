// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface CreateSourceAccountRequest {
  readonly displayName: string;
  readonly host: string;
  readonly port: number;
  readonly useSsl: boolean;
  readonly userName: string;
  readonly password: string;
}
