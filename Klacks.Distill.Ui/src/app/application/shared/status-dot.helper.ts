// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The status dots of an account and of the last pass (shown on the dashboard and in the account list of the settings). An account: red when its state needs attention (mailboxState), amber when its last
 * error is only a warning, grey when it is switched off or was never read, else green. The last pass: green when it
 * completed, red when it failed, grey for any other outcome.
 * @param account - The account as the API reports it
 * @param pass - The last pass of the pipeline status
 */
import { PipelineLastPass } from '../../domain/models/pipeline/pipeline-last-pass.interface';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { mailboxState } from '../mailboxes/mailbox-state.helper';
import { StatusDot } from './status-dot.type';

export function accountDotOf(account: SourceAccountSummary): StatusDot {
  if (mailboxState(account).needsAttention) return 'danger';
  if (account.lastError) return 'warning';
  if (!account.isEnabled || account.lastSyncUtc === null) return 'off';
  return 'ok';
}

export function passDotOf(pass: PipelineLastPass): StatusDot {
  if (pass.outcome === 'Completed') return 'ok';
  return pass.outcome === 'Failed' ? 'danger' : 'off';
}
