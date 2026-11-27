// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface ProviderSaveOutcome {
  readonly saved: boolean;
  readonly errorKey: string | null;
}
