// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The identity a hidden user name field carries next to a secret field that is not the Distill sign-in password, so a password
 * manager never connects that secret with the one saved account of this origin (the owner). The text is display-only: it
 * is never put into a request. A mailbox is identified by its user name (the one that is sent and shown in the list), and
 * a mailbox user name that happens to be the owner name gets a prefix; an API key by the fixed text "api-key:" and the
 * provider id; a Slack key by the fixed text "slack-token:" and the name of the account; a Mastodon token by "mastodon-token:" and the name of the account; the key of Klacks.Stt by the fixed text
 * "speech-key:klacks-stt".
 * @param userName - The user name of the mailbox
 * @param providerId - The id of the AI provider
 * @param accountLabel - The name of the Slack account as shown or typed (may be empty)
 */
import { OWNER_USERNAME } from '../constants/owner-username.constants';

const MAILBOX_IDENTITY_PREFIX = 'mailbox:';
const API_KEY_IDENTITY_PREFIX = 'api-key:';
const SLACK_TOKEN_IDENTITY_PREFIX = 'slack-token:';
const MASTODON_TOKEN_IDENTITY_PREFIX = 'mastodon-token:';
const SPEECH_KEY_IDENTITY = 'speech-key:klacks-stt';

export function mailboxIdentity(userName: string): string {
  const name = userName.trim();
  return name === '' || name.toLowerCase() === OWNER_USERNAME ? `${MAILBOX_IDENTITY_PREFIX}${name}` : name;
}

export function apiKeyIdentity(providerId: string): string {
  return `${API_KEY_IDENTITY_PREFIX}${providerId}`;
}

export function slackTokenIdentity(accountLabel: string): string {
  return `${SLACK_TOKEN_IDENTITY_PREFIX}${accountLabel.trim()}`;
}

export function mastodonTokenIdentity(accountLabel: string): string {
  return `${MASTODON_TOKEN_IDENTITY_PREFIX}${accountLabel.trim()}`;
}

export function speechKeyIdentity(): string {
  return SPEECH_KEY_IDENTITY;
}
