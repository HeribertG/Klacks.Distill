// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The name an account row shows. A mail account keeps its display name exactly. A Slack account shows its display name
 * (the workspace name by default) unless it is empty or only Slack's raw team id (the API's last fallback when Slack gave
 * neither name nor domain), then its workspace address, and null when that is empty too (the page shows a placeholder).
 * isSlackTeamId tells whether a text has the shape of a Slack team id: "T" followed by at least eight upper-case letters
 * or digits.
 * @param account - The account as the API listed it
 * @param value - The text to check
 */
import { SLACK_KIND } from '../constants/source-kinds.constants';
import { SourceAccountSummary } from '../models/mailboxes/source-account-summary.interface';

const SLACK_TEAM_ID = /^T[A-Z0-9]{8,}$/;

export function isSlackTeamId(value: string): boolean {
  return SLACK_TEAM_ID.test(value);
}

export function accountName(account: SourceAccountSummary): string | null {
  if (account.kind !== SLACK_KIND) return account.displayName;
  const name = account.displayName.trim();
  if (name !== '' && !isSlackTeamId(name)) return name;
  const workspace = account.host.trim();
  return workspace !== '' ? workspace : null;
}
