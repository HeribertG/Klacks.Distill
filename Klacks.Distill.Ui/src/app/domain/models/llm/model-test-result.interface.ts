// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The test call of one model in a log row of the model update. errorKind is a category of the API (Timeout, Unauthorized,
 * RateLimited, BadAnswer, Unreachable, DestinationNotApproved, Other, or a value a later version adds) and null when the test passed.
 */
export interface ModelTestResult {
  readonly apiModelId: string;
  readonly modelName: string;
  readonly passed: boolean;
  readonly errorKind: string | null;
  readonly durationMs: number;
}
