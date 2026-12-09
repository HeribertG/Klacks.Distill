// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Test data of the setup playbook: one run as the server answers it, with overrides.
 * @param overrides - The members that differ from the mail run at its first step
 */
import { SetupPlaybookRun } from '../domain/models/setup-playbook/setup-playbook-run.interface';

export const setupPlaybookRunOf = (overrides: Partial<SetupPlaybookRun> = {}): SetupPlaybookRun => ({
  kind: 'Imap',
  playbookKey: 'mail-generic',
  name: 'Mail',
  prepare: ['a'],
  step: { id: 'address', title: 't', text: 'x', why: 'w' },
  nextTitle: 'n',
  stepNumber: 1,
  stepCount: 3,
  finished: false,
  picks: [],
  failure: null,
  halted: false,
  haltedAccountId: null,
  fallback: null,
  ...overrides,
});
