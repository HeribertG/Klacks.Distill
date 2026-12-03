// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface OwnerNotificationTestResult {
  readonly textKey: string | null;
  readonly seconds: number | null;
  readonly delivered: boolean;
  readonly sessionEnded: boolean;
}
