// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceAuthKind } from './source-auth-kind.type';

export interface SourceAccountSummary {
  readonly id: string;
  readonly displayName: string;
  readonly host: string;
  readonly userName: string;
  readonly folder: string;
  readonly isEnabled: boolean;
  readonly lastSyncUtc: string | null;
  readonly lastError: string | null;
  readonly authKind: SourceAuthKind;
  readonly needsSignIn: boolean;
}
