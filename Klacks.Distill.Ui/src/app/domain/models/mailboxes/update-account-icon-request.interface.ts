// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AccountIconKey } from './account-icon-key.type';

export interface UpdateAccountIconRequest {
  readonly iconKey: AccountIconKey | null;
}
