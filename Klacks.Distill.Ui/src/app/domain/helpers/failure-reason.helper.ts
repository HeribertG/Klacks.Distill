// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the failure reason the API sent for a given-up message; a value the UI does not know counts as "Other".
 * @param raw - The failureReason field as it came from the API
 */
import { OTHER_FAILURE, SKIPPED_AFTER_FAILED_PASSES } from '../constants/failure-reason.constants';
import { FailureReason } from '../models/messages/failure-reason.type';

export function failureReasonOf(raw: string | null | undefined): FailureReason {
  return raw === SKIPPED_AFTER_FAILED_PASSES ? SKIPPED_AFTER_FAILED_PASSES : OTHER_FAILURE;
}
