// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface PrivateDestinationWriteResult {
  readonly destinationErrorKey: string | null;
  readonly portErrorKey: string | null;
  readonly noteErrorKey: string | null;
  readonly errorKey: string | null;
  readonly sessionEnded: boolean;
}
