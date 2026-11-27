// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { slackTokenErrorKey } from './slack-token.helper';

describe('slackTokenErrorKey', () => {
  it.each(['', '   ', '\t\n'])('asks for the key when the field is empty (%j)', (value) => {
    expect(slackTokenErrorKey(value)).toBe('slack-token.error.empty');
  });

  it.each(['xoxb-1-2-3', 'xoxe-1-2', 'xapp-1-2', 'XOXP-1-2', 'my mailbox password', 'https://team.slack.com', 'oxp-1'])(
    'refuses %j before anything is sent, because it is not a user token',
    (value) => {
      expect(slackTokenErrorKey(value)).toBe('slack-token.error.not-user-token');
    },
  );

  it.each(['xoxp-1111-2222-3333-abc', '  xoxp-1111-2222-3333-abc  '])('accepts the user token %j, also with spaces at its ends', (value) => {
    expect(slackTokenErrorKey(value)).toBeNull();
  });
});
