// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n keys of the plain-language texts of the model update: why a provider was skipped (the value of "skipped" of the
 * answer) and what category a failed test call had (errorKind of the log). A value the UI does not know gives the generic key,
 * so a later API version cannot leave a hole in the text. The keys are written out in full so the catalogue guard sees them.
 * @param skipped - The value of "skipped" of a provider of the answer
 * @param errorKind - The errorKind of a test result of the log; null when the test passed
 */
const SKIPPED_UNKNOWN_KEY = 'ai-settings.sync.skipped.unknown';
const ERROR_KIND_UNKNOWN_KEY = 'ai-settings.sync-log.error-kind.unknown';

const SKIPPED_TEXT_KEYS: ReadonlyMap<string, string> = new Map([
  ['NoKey', 'ai-settings.sync.skipped.no-key'],
  ['BudgetExhausted', 'ai-settings.sync.skipped.budget-exhausted'],
  ['ProviderError', 'ai-settings.sync.skipped.provider-error'],
  ['Unreachable', 'ai-settings.sync.skipped.unreachable'],
  ['TestLimitReached', 'ai-settings.sync.skipped.test-limit-reached'],
  ['ChangedDuringSync', 'ai-settings.sync.skipped.changed-during-sync'],
  ['KeyRejected', 'ai-settings.sync.skipped.key-rejected'],
  ['DestinationNotApproved', 'ai-settings.sync.skipped.destination-not-approved'],
]);

const ERROR_KIND_TEXT_KEYS: ReadonlyMap<string, string> = new Map([
  ['Timeout', 'ai-settings.sync-log.error-kind.timeout'],
  ['Unauthorized', 'ai-settings.sync-log.error-kind.unauthorized'],
  ['RateLimited', 'ai-settings.sync-log.error-kind.rate-limited'],
  ['BadAnswer', 'ai-settings.sync-log.error-kind.bad-answer'],
  ['Unreachable', 'ai-settings.sync-log.error-kind.unreachable'],
  ['DestinationNotApproved', 'ai-settings.sync-log.error-kind.destination-not-approved'],
  ['Other', 'ai-settings.sync-log.error-kind.other'],
]);

export const skippedTextKey = (skipped: string): string => SKIPPED_TEXT_KEYS.get(skipped) ?? SKIPPED_UNKNOWN_KEY;

export const errorKindTextKey = (errorKind: string | null): string =>
  errorKind === null ? ERROR_KIND_UNKNOWN_KEY : (ERROR_KIND_TEXT_KEYS.get(errorKind) ?? ERROR_KIND_UNKNOWN_KEY);
