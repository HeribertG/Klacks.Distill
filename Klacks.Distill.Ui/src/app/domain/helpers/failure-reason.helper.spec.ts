// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { failureReasonOf } from './failure-reason.helper';

describe('failureReasonOf', () => {
  it.each([
    ['SkippedAfterFailedPasses', 'SkippedAfterFailedPasses'],
    ['Other', 'Other'],
    ['SomethingNew', 'Other'],
    ['skippedafterfailedpasses', 'Other'],
    ['', 'Other'],
    [null, 'Other'],
    [undefined, 'Other'],
  ] as const)('reads %j as %s', (raw, expected) => {
    expect(failureReasonOf(raw)).toBe(expected);
  });
});
