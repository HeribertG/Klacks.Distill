// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Text keys of the open links in Outlook of a Microsoft mailbox: its state ("not set up", "set up", "needs a new setup") and the
 * label of the command ("set up", or "set up again" once it was set up or needs it; "sign the mailbox in again first" while the
 * mailbox needs a new sign-in, which blocks the command). A state this UI does not know, or none (an older API), counts as not set up.
 * @param state - mailOpenLinkState of the account
 * @param needsSignIn - True while the mailbox needs a new Microsoft sign-in
 */
import { MailOpenLinkState } from '../../domain/models/mailboxes/mail-open-link-state.type';

const ENABLED: MailOpenLinkState = 'Enabled';
const NEEDS_RENEWAL: MailOpenLinkState = 'NeedsRenewal';

export function openLinksStateKey(state: string | undefined): string {
  if (state === ENABLED) return 'mailboxes.open-links.enabled';
  return state === NEEDS_RENEWAL ? 'mailboxes.open-links.needs-renewal' : 'mailboxes.open-links.not-set-up';
}

export function openLinksNeedsRenewal(state: string | undefined): boolean {
  return state === NEEDS_RENEWAL;
}

export function openLinksActionLabelKey(state: string | undefined, needsSignIn = false): string {
  if (needsSignIn) return 'mailboxes.action.open-links-sign-in-first-label';
  return state === ENABLED || state === NEEDS_RENEWAL ? 'mailboxes.action.open-links-again-label' : 'mailboxes.action.open-links-label';
}
