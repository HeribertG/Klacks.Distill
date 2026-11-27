// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The kind and sign-in of a source account in plain words, as an i18n key, one rule for every page that lists accounts:
 * Slack, a mailbox with the Microsoft sign-in, or a mailbox with a password.
 * @param account - The account as the API reports it
 */
import { MICROSOFT_AUTH_KIND, SLACK_KIND } from '../../domain/constants/source-kinds.constants';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { MICROSOFT_SIGN_IN_KEY, PASSWORD_SIGN_IN_KEY, SLACK_KIND_KEY } from './account-kind-keys.constants';

export function accountKindKey(account: SourceAccountSummary): string {
  if (account.kind === SLACK_KIND) return SLACK_KIND_KEY;
  return account.authKind === MICROSOFT_AUTH_KIND ? MICROSOFT_SIGN_IN_KEY : PASSWORD_SIGN_IN_KEY;
}
