// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signInStateOf } from './sign-in-state.helper';

describe('signInStateOf', () => {
  it.each([
    ['waiting', 'waiting'],
    ['ended', 'ended'],
    [' ended ', 'ended'],
  ])('reads the header %j as %s', (value, expected) => {
    expect(signInStateOf(value)).toBe(expected);
  });

  it.each([null, '', 'Ended', 'WAITING', 'gone', 'waiting, ended'])('reads %j as missing, so the dialog treats the answer as unclear', (value) => {
    expect(signInStateOf(value)).toBe('missing');
  });
});
