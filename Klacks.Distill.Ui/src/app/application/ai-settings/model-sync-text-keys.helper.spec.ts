// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { errorKindTextKey, skippedTextKey } from './model-sync-text-keys.helper';

describe('skippedTextKey', () => {
  it.each([
    ['NoKey', 'ai-settings.sync.skipped.no-key'],
    ['BudgetExhausted', 'ai-settings.sync.skipped.budget-exhausted'],
    ['ProviderError', 'ai-settings.sync.skipped.provider-error'],
    ['Unreachable', 'ai-settings.sync.skipped.unreachable'],
    ['TestLimitReached', 'ai-settings.sync.skipped.test-limit-reached'],
    ['ChangedDuringSync', 'ai-settings.sync.skipped.changed-during-sync'],
    ['KeyRejected', 'ai-settings.sync.skipped.key-rejected'],
    ['DestinationNotApproved', 'ai-settings.sync.skipped.destination-not-approved'],
  ])('gives the key of %s', (skipped, key) => {
    expect(skippedTextKey(skipped)).toBe(key);
  });

  it.each(['Sleeping', '', 'nokey', 'constructor', '__proto__'])('gives the generic key for the unknown value "%s"', (skipped) => {
    expect(skippedTextKey(skipped)).toBe('ai-settings.sync.skipped.unknown');
  });
});

describe('errorKindTextKey', () => {
  it.each([
    ['Timeout', 'ai-settings.sync-log.error-kind.timeout'],
    ['Unauthorized', 'ai-settings.sync-log.error-kind.unauthorized'],
    ['RateLimited', 'ai-settings.sync-log.error-kind.rate-limited'],
    ['BadAnswer', 'ai-settings.sync-log.error-kind.bad-answer'],
    ['Unreachable', 'ai-settings.sync-log.error-kind.unreachable'],
    ['DestinationNotApproved', 'ai-settings.sync-log.error-kind.destination-not-approved'],
    ['Other', 'ai-settings.sync-log.error-kind.other'],
  ])('gives the key of %s', (kind, key) => {
    expect(errorKindTextKey(kind)).toBe(key);
  });

  it.each([null, 'Sleeping', 'toString'])('gives the generic key for %s', (kind) => {
    expect(errorKindTextKey(kind)).toBe('ai-settings.sync-log.error-kind.unknown');
  });
});
