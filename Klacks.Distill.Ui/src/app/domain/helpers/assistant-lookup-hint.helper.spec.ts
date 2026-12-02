// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { answeredWithoutLookup } from './assistant-lookup-hint.helper';

describe('answeredWithoutLookup', () => {
  it('marks an answer without any skill call that holds a digit', () => {
    expect(answeredWithoutLookup(0, 'You have 12 open notes.')).toBe(true);
  });

  it('marks a digit of another script too', () => {
    expect(answeredWithoutLookup(0, 'لديك ٣ ملاحظات')).toBe(true);
  });

  it('leaves an answer without any skill call and without a digit alone', () => {
    expect(answeredWithoutLookup(0, 'Hello, how can I help?')).toBe(false);
  });

  it('leaves an answer alone that used a skill, with or without a digit', () => {
    expect(answeredWithoutLookup(1, 'You have 12 open notes.')).toBe(false);
    expect(answeredWithoutLookup(2, 'Nothing is open.')).toBe(false);
  });

  it('never marks when the count was not reported', () => {
    expect(answeredWithoutLookup(undefined, 'You have 12 open notes.')).toBe(false);
  });
});
