// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface MastodonAccountCreated {
  readonly accountId: string;
  readonly instanceHost: string;
  readonly acct: string;
  readonly scopesProven: boolean;
}
