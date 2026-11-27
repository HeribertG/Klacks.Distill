// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { safeSlackOpenUrl } from './slack-open-url.helper';

describe('safeSlackOpenUrl', () => {
  it.each([
    ['https://team-muster.slack.com/archives/D0123ABCD/p1764230400123456', 'https://team-muster.slack.com/archives/D0123ABCD/p1764230400123456'],
    [
      'https://team.slack.com/archives/C0123/p1764230400123456?thread_ts=1764230300.000100&cid=C0123',
      'https://team.slack.com/archives/C0123/p1764230400123456?thread_ts=1764230300.000100&cid=C0123',
    ],
    ['https://acme.enterprise.slack.com/archives/C1/p1', 'https://acme.enterprise.slack.com/archives/C1/p1'],
    ['https://TEAM.Slack.COM/archives/D1/p1', 'https://team.slack.com/archives/D1/p1'],
    ['https://team.slack.com:443/archives/D1/p1', 'https://team.slack.com/archives/D1/p1'],
  ])('accepts the Slack message address %s', (value, expected) => {
    expect(safeSlackOpenUrl(value)).toBe(expected);
  });

  it.each([
    'http://team.slack.com/archives/D1/p1',
    'javascript:alert(1)',
    'data:text/html,x',
    '/archives/D1/p1',
    '',
    'https://slack.com/archives/D1/p1',
    'https://.slack.com/archives/D1/p1',
    'https://team.slack.com./archives/D1/p1',
    'https://slack.com.evil.example/archives/D1/p1',
    'https://team.slack.com.evil.example/',
    'https://evilslack.com/',
    'https://team-slack.com/',
    'https://team.slack.co/',
    'https://team.slаck.com/',
    'https://user:secret@team.slack.com/',
    'https://team.slack.com@evil.example/',
    'https://x@team.slack.com/',
    'https://team.slack.com:8443/',
    'https://team.slack.com%2eevil.example/',
    'https://te_am.slack.com/',
    'https://-team.slack.com/',
    'https://team-.slack.com/',
  ])('refuses %s', (value) => {
    expect(safeSlackOpenUrl(value)).toBeNull();
  });

  it('gives no link when the note has none', () => {
    expect(safeSlackOpenUrl(null)).toBeNull();
  });
});
