// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The 202 answer of a change a session signed in with a recovery code only announced: from when it may be done. */
export interface AnnouncedChange {
  readonly effectiveUtc: string;
}
