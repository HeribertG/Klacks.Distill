// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { mastodonTokenErrorKey } from './mastodon-token.helper';

const GOOD = 'AbCdEf0123456789-_AbCdEf0123456789xyz';

describe('mastodonTokenErrorKey', () => {
  it.each([GOOD, `  ${GOOD}  `, 'a'.repeat(16), 'a'.repeat(200)])('accepts %j', (token) => {
    expect(mastodonTokenErrorKey(token)).toBeNull();
  });

  it.each(['', '   ', '\n\t'])('refuses the empty text %j', (token) => {
    expect(mastodonTokenErrorKey(token)).toBe('mastodon-token.error.empty');
  });

  it.each(['a'.repeat(15), 'a'.repeat(201), 'x'])('refuses a length outside 16 to 200 (%j)', (token) => {
    expect(mastodonTokenErrorKey(token)).toBe('mastodon-token.error.length');
  });

  it.each([
    'AbCdEf0123456789 AbCdEf0123456789',
    'AbCdEf0123456789\nAbCdEf0123456789',
    'AbCdEf0123456789\tAbCdEf0123456789',
    'AbCdEf0123456789\u00a0AbCdEf0123456789',
    'AbCdEf0123456789\u200bAbCdEf0123456789',
    'AbCdEf0123456789\u0007AbCdEf0123456789',
    'AbCdEf0123456789äAbCdEf0123456789',
  ])('refuses a hidden or non-ASCII character inside (%j)', (token) => {
    expect(mastodonTokenErrorKey(token)).toBe('mastodon-token.error.hidden-characters');
  });

  it('never repeats the text in the key', () => {
    expect(mastodonTokenErrorKey(`${GOOD} ${GOOD}`)).not.toContain('AbCdEf');
  });
});
