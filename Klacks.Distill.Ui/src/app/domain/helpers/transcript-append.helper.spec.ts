// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { appendTranscript } from './transcript-append.helper';

describe('appendTranscript', () => {
  it('puts the transcript into an empty field and behind typed text with one space', () => {
    expect(appendTranscript('', ' Was ist offen? ', 2000)).toBe('Was ist offen?');
    expect(appendTranscript('   ', 'Hallo', 2000)).toBe('Hallo');
    expect(appendTranscript('Erstens  ', 'zweitens', 2000)).toBe('Erstens zweitens');
  });

  it('keeps the field as it is for an empty transcript', () => {
    expect(appendTranscript('Typed ', '   ', 2000)).toBe('Typed ');
  });

  it('cuts to the limit, and never inside a surrogate pair', () => {
    expect(appendTranscript('a'.repeat(1995), 'bbbbbbbbbb', 2000)).toHaveLength(2000);
    expect(appendTranscript('', `${'x'.repeat(9)}\u{1F600}`, 10)).toBe('x'.repeat(9));
  });
});
