// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Text keys of the open links in Outlook of a Microsoft mailbox: its state ("not set up", "set up", "needs a new setup"; while not
 * set up, "do not ask again" says that the notes open the inbox) and the
 * label of the command ("set up", or "set up again" once it was set up or needs it; "sign the mailbox in again first" while the
 * mailbox needs a new sign-in, which blocks the command). A state this UI does not know, or none (an older API), counts as not set up.
 * @param state - mailOpenLinkState of the account
 * @param needsSignIn - True while the mailbox needs a new Microsoft sign-in
 * @param declined - True when the owner said "do not ask again" for the setup
 */
import { MailOpenLinkState } from '../../domain/models/mailboxes/mail-open-link-state.type';

const ENABLED: MailOpenLinkState = 'Enabled';
const NEEDS_RENEWAL: MailOpenLinkState = 'NeedsRenewal';

export function openLinksStateKey(state: string | undefined, declined = false): string {
  if (state === ENABLED) return 'mailboxes.open-links.enabled';
  if (declined) return 'mailboxes.open-links.declined';
  return state === NEEDS_RENEWAL ? 'mailboxes.open-links.needs-renewal' : 'mailboxes.open-links.not-set-up';
}

export function openLinksEnabled(state: string | undefined): boolean {
  return state === ENABLED;
}

export function openLinksNeedsRenewal(state: string | undefined): boolean {
  return state === NEEDS_RENEWAL;
}

export function openLinksActionLabelKey(state: string | undefined, needsSignIn = false): string {
  if (needsSignIn) return 'mailboxes.action.open-links-sign-in-first-label';
  return state === ENABLED || state === NEEDS_RENEWAL ? 'mailboxes.action.open-links-again-label' : 'mailboxes.action.open-links-label';
}
