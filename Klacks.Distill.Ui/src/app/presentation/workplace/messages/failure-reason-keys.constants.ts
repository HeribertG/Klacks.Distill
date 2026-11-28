// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { FailureReason } from '../../../domain/models/messages/failure-reason.type';

export const FAILURE_REASON_KEYS: Readonly<Record<FailureReason, string>> = {
  SkippedAfterFailedPasses: 'messages.failed.reason.skipped-after-failed-passes',
  Other: 'messages.failed.reason.other',
};
