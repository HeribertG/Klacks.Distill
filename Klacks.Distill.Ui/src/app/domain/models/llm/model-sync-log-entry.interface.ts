// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ModelTestResult } from './model-test-result.interface';

/**
 * One row of GET /api/llm/models/sync-log: what one model update newly stored, failed or switched off at one provider, with
 * the names and the test calls. syncedAt is a UTC timestamp.
 */
export interface ModelSyncLogEntry {
  readonly id: string;
  readonly providerId: string;
  readonly providerName: string;
  readonly syncedAt: string;
  readonly newModelsCount: number;
  readonly failedModelsCount: number;
  readonly deactivatedModelsCount: number;
  readonly newModelNames: readonly string[];
  readonly failedModelNames: readonly string[];
  readonly deactivatedModelNames: readonly string[];
  readonly modelTestResults: readonly ModelTestResult[];
}
