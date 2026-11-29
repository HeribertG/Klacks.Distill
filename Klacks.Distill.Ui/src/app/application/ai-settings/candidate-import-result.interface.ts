// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CandidateImportStatus } from './candidate-import-status.type';

/**
 * The result of creating one discovered provider: which one, what happened, and for a failure the i18n key of the error text
 * (null when the session ended, then no text follows). apiUnreachable is true when the API gave no answer to the request, so the
 * series stops there.
 */
export interface CandidateImportResult {
  readonly providerId: string;
  readonly providerName: string;
  readonly status: CandidateImportStatus;
  readonly errorKey: string | null;
  readonly sessionEnded: boolean;
  readonly apiUnreachable: boolean;
}
