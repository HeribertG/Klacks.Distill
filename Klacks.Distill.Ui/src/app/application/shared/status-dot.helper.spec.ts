// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PipelineOutcome } from '../../domain/models/pipeline/pipeline-outcome.type';
import { dashboardAccount, dashboardStatus } from '../../testing/dashboard.testing';
import { accountDotOf, passDotOf } from './status-dot.helper';

describe('accountDotOf', () => {
  it('is red when the account needs attention: a new sign-in or a failed read', () => {
    expect(accountDotOf(dashboardAccount({ needsSignIn: true }))).toBe('danger');
    expect(accountDotOf(dashboardAccount({ lastError: 'AuthenticationException' }))).toBe('danger');
    expect(accountDotOf(dashboardAccount({ lastError: 'SomethingNew' }))).toBe('danger');
  });

  it('is amber for a warning, also on a switched-off account', () => {
    expect(accountDotOf(dashboardAccount({ kind: 'Telegram', authKind: 'TelegramSession', lastError: 'TelegramFloodWait' }))).toBe('warning');
    expect(accountDotOf(dashboardAccount({ lastError: 'MailSkippedAfterFailedPasses', isEnabled: false }))).toBe('warning');
  });

  it('is grey when switched off or never read, green when fine', () => {
    expect(accountDotOf(dashboardAccount({ isEnabled: false }))).toBe('off');
    expect(accountDotOf(dashboardAccount({ lastSyncUtc: null }))).toBe('off');
    expect(accountDotOf(dashboardAccount())).toBe('ok');
  });
});

describe('passDotOf', () => {
  const passWith = (outcome: PipelineOutcome) => {
    const pass = dashboardStatus().lastPass;
    if (pass === null) throw new Error('test status has no pass');
    return { ...pass, outcome };
  };

  it('is green for a completed pass, red for a failed one and grey otherwise', () => {
    expect(passDotOf(passWith('Completed'))).toBe('ok');
    expect(passDotOf(passWith('Failed'))).toBe('danger');
    expect(passDotOf(passWith('Cancelled'))).toBe('off');
    expect(passDotOf(passWith('Exploded' as PipelineOutcome))).toBe('off');
  });
});
