// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceAccountSummary } from '../models/mailboxes/source-account-summary.interface';
import { accountName, isSlackTeamId, listedAccountName, slackAccountName } from './account-name.helper';

const slack = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 's-1',
  displayName: 'Team Muster',
  host: 'team-muster.slack.com',
  userName: 'anna',
  folder: '',
  isEnabled: true,
  lastSyncUtc: null,
  lastError: null,
  authKind: 'SlackUserToken',
  needsSignIn: false,
  kind: 'Slack',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  ...overrides,
});

describe('isSlackTeamId', () => {
  it.each(['T0123ABCD', 'T024BE7LD', 'T0BKFP31R1V', 'T0123456789A'])('recognises the raw team id %s', (value) => {
    expect(isSlackTeamId(value)).toBe(true);
  });

  it.each(['TECHNOLOGY', 'TESTKONTO', 'TEAMWORK', 'TRANSPORTER', 'T0123456789AB'])('keeps %s as a name (no digit, or longer than 12)', (value) => {
    expect(isSlackTeamId(value)).toBe(false);
  });

  it.each(['Team Muster', 'TEAM', 'T0123abcd', 'T01 23ABCD', 'X0123ABCD', 'T0123', '', ' T0123ABCD'])('takes %j for a name', (value) => {
    expect(isSlackTeamId(value)).toBe(false);
  });
});

describe('accountName', () => {
  it('keeps the display name of a Slack account', () => {
    expect(accountName(slack())).toBe('Team Muster');
  });

  it.each(['', '   '])('takes the workspace address when the display name is %j', (displayName) => {
    expect(accountName(slack({ displayName }))).toBe('team-muster.slack.com');
  });

  it.each(['T0123ABCD', 'TESTKONTO1'])('shows the name %s in the shape of a team id when a workspace address is there', (displayName) => {
    expect(accountName(slack({ displayName, host: 'team.slack.com' }))).toBe(displayName);
  });

  it('has no name when neither a usable display name nor a workspace address is there', () => {
    expect(accountName(slack({ displayName: 'T0123ABCD', host: '' }))).toBeNull();
    expect(accountName(slack({ displayName: 'TESTKONTO1', host: ' ' }))).toBeNull();
    expect(accountName(slack({ displayName: ' ', host: '  ' }))).toBeNull();
  });

  it('keeps the display name of a mail account exactly as it is', () => {
    expect(accountName(slack({ kind: 'Imap', authKind: 'Password', displayName: 'T0123ABCD' }))).toBe('T0123ABCD');
    expect(accountName(slack({ kind: 'Imap', authKind: 'Password', displayName: '' }))).toBe('');
  });
});

describe('slackAccountName', () => {
  it('keeps a usable name, trimmed', () => {
    expect(slackAccountName('  Team Muster ', 'team-muster.slack.com')).toBe('Team Muster');
  });

  it.each(['', '  '])('takes the workspace address when the name is %j', (name) => {
    expect(slackAccountName(name, ' team-muster.slack.com ')).toBe('team-muster.slack.com');
  });

  it('treats a name in the shape of a team id as the raw id only while the workspace address is empty', () => {
    expect(slackAccountName('T0123ABCD', '')).toBeNull();
    expect(slackAccountName('TESTKONTO1', '')).toBeNull();
    expect(slackAccountName('TESTKONTO1', 'team.slack.com')).toBe('TESTKONTO1');
    expect(slackAccountName('T0123ABCD', 'team.slack.com')).toBe('T0123ABCD');
  });

  it('has no name when both are empty', () => {
    expect(slackAccountName('', ' ')).toBeNull();
  });
});

describe('listedAccountName', () => {
  const ACCOUNTS = [slack({ displayName: 'T0123ABCD', host: '' }), slack({ id: 'm-1', kind: 'Imap', authKind: 'Password', displayName: 'Privat' })];

  it('names a listed account by the rule of accountName', () => {
    expect(listedAccountName(ACCOUNTS, 's-1', 'T0123ABCD', true)).toBeNull();
    expect(listedAccountName([slack({ displayName: 'TESTKONTO1' })], 's-1', 'TESTKONTO1', true)).toBe('TESTKONTO1');
    expect(listedAccountName(ACCOUNTS, 'm-1', 'Alter Name', false)).toBe('Privat');
  });

  it('has no name for a chat row of an account that is not listed when its name is only a raw team id', () => {
    expect(listedAccountName(ACCOUNTS, 's-9', ' T0999ABCDE ', true)).toBeNull();
  });

  it('keeps the name of a row whose account is not listed otherwise', () => {
    expect(listedAccountName(ACCOUNTS, 's-9', 'Team', true)).toBe('Team');
    expect(listedAccountName([], 'm-9', 'T0123ABCD', false)).toBe('T0123ABCD');
  });
});
