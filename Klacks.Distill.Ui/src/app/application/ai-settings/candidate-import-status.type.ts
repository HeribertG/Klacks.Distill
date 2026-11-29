// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What happened to one discovered provider: created, exists (409, a provider with this id is stored already), failed
 * (any other refusal or no answer) or skipped (no request was sent, because the API did not answer the one before).
 */
export type CandidateImportStatus = 'created' | 'exists' | 'failed' | 'skipped';
