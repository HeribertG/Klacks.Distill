// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Why Distill gave a message up, as the UI knows it: "SkippedAfterFailedPasses" (a mail failed in three passes in a row
 * and was skipped) or "Other" (every other failure, and every value the UI does not know).
 */
export type FailureReason = 'SkippedAfterFailedPasses' | 'Other';
