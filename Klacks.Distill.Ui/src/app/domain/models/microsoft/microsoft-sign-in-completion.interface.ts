// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface MicrosoftSignInCompletion {
  readonly accountId: string;
  readonly renewed: boolean;
  readonly mailboxVerified: boolean;
  readonly openLinksEnabled?: boolean;
}
