// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { microphoneFailureOf } from './microphone-failure.helper';

const named = (name: string): { name: string } => ({ name });

describe('microphoneFailureOf', () => {
  it.each(['NotAllowedError', 'SecurityError'])('says denied for %s', (name) => {
    expect(microphoneFailureOf(named(name))).toBe('denied');
  });

  it.each(['NotFoundError', 'DevicesNotFoundError', 'OverconstrainedError'])('says no device for %s', (name) => {
    expect(microphoneFailureOf(named(name))).toBe('no-device');
  });

  it.each([named('NotReadableError'), named('AbortError'), new Error('x'), 'text', null, undefined, 42])('says failed for anything else (%j)', (error) => {
    expect(microphoneFailureOf(error)).toBe('failed');
  });

  it('reads a real DOMException by its name', () => {
    expect(microphoneFailureOf(new DOMException('blocked', 'NotAllowedError'))).toBe('denied');
  });
});
