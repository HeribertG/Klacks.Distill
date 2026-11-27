// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The name an account row shows. A mail account keeps its display name exactly. A Slack account shows its display name
 * (the workspace name by default) unless it is empty or only Slack's raw team id (the API's last fallback when Slack gave
 * neither name nor domain), then its workspace address, and null when that is empty too (the page shows a placeholder).
 * slackAccountName applies the same rule to a name and a workspace address that do not come from the list (the answer of
 * a create). isSlackTeamId tells whether a text has the shape of a Slack team id: "T" followed by at least eight upper-case
 * letters or digits.
 * @param account - The account as the API listed it
 * @param displayName - The name of a Slack account, possibly empty or a raw team id
 * @param workspaceAddress - The workspace address of a Slack account, possibly empty
 * @param value - The text to check
 */
import { SLACK_KIND } from '../constants/source-kinds.constants';
import { SourceAccountSummary } from '../models/mailboxes/source-account-summary.interface';

const SLACK_TEAM_ID = /^T[A-Z0-9]{8,}$/;

export function isSlackTeamId(value: string): boolean {
  return SLACK_TEAM_ID.test(value);
}

export function accountName(account: SourceAccountSummary): string | null {
  return account.kind === SLACK_KIND ? slackAccountName(account.displayName, account.host) : account.displayName;
}

export function slackAccountName(displayName: string, workspaceAddress: string): string | null {
  const name = displayName.trim();
  if (name !== '' && !isSlackTeamId(name)) return name;
  const workspace = workspaceAddress.trim();
  return workspace !== '' ? workspace : null;
}
