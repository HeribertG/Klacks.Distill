// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The name an account row shows. A mail account keeps its display name exactly. A Slack account shows its display name
 * (the workspace name by default) unless it is empty, then its workspace address, and null when that is empty too (the page
 * shows a placeholder). The API falls back to Slack's raw team id only when Slack gave neither a workspace name nor a
 * domain, and the workspace address is that domain, so a display name in the shape of a team id counts as the raw id only
 * while the workspace address is empty; with an address it is a name the user chose (for example "TESTKONTO1") and is
 * shown. slackAccountName applies the same rule to a name and a workspace address that do not come from the list (the
 * answer of a create). isSlackTeamId tells whether a text has the shape of a Slack team id: "T" followed by 8 to 11
 * upper-case letters or digits with at least one digit among them (9 to 12 characters in all). listedAccountName names the
 * account of a list row (a note, a stored or given-up message): by the rule of accountName when the account is in the
 * account list, otherwise by the account name of the row, except that a chat row whose name has the shape of a team id has
 * no name (the row carries no workspace address, so the shape alone decides there).
 * @param account - The account as the API listed it
 * @param accounts - The accounts as the API listed them; empty when they could not be read
 * @param accountId - The account id of the row
 * @param rowAccountName - The account name the row carries
 * @param chat - True when the row is a chat message
 * @param displayName - The name of a Slack account, possibly empty or a raw team id
 * @param workspaceAddress - The workspace address of a Slack account, possibly empty
 * @param value - The text to check
 */
import { SLACK_KIND } from '../constants/source-kinds.constants';
import { SourceAccountSummary } from '../models/mailboxes/source-account-summary.interface';

const SLACK_TEAM_ID = /^T(?=[A-Z0-9]*\d)[A-Z0-9]{8,11}$/;

export function isSlackTeamId(value: string): boolean {
  return SLACK_TEAM_ID.test(value);
}

export function accountName(account: SourceAccountSummary): string | null {
  return account.kind === SLACK_KIND ? slackAccountName(account.displayName, account.host) : account.displayName;
}

export function listedAccountName(
  accounts: readonly SourceAccountSummary[],
  accountId: string,
  rowAccountName: string,
  chat: boolean,
): string | null {
  const account = accounts.find((candidate) => candidate.id === accountId);
  if (account !== undefined) return accountName(account);
  return chat && isSlackTeamId(rowAccountName.trim()) ? null : rowAccountName;
}

export function slackAccountName(displayName: string, workspaceAddress: string): string | null {
  const name = displayName.trim();
  const workspace = workspaceAddress.trim();
  if (name !== '' && (workspace !== '' || !isSlackTeamId(name))) return name;
  return workspace !== '' ? workspace : null;
}
