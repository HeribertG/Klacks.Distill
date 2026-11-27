// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * State of a stored bulk mail as the UI names it: "waiting" (judged important, the note is still to be written), "done"
 * (checked, kept without a note) or "pending" (a later pass looks at it again).
 */
export type BulkState = 'waiting' | 'done' | 'pending';
