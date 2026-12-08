// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The block "Erweitert" below the accounts card: the rule an own Microsoft application id has to meet (the same as on the
 * server), its longest length for the input field, and the i18n keys of its states and answers.
 */
export const MICROSOFT_CLIENT_ID_MAX_LENGTH = 100;
export const MICROSOFT_CLIENT_ID_PATTERN = /^[A-Za-z0-9-]{1,100}$/;
export const MICROSOFT_ADVANCED_KEYS = {
  standard: 'mailboxes.advanced.state-standard',
  own: 'mailboxes.advanced.state-own',
  off: 'mailboxes.advanced.state-off',
  saved: 'mailboxes.advanced.saved',
  resetDone: 'mailboxes.advanced.reset-done',
  invalid: 'mailboxes.advanced.invalid',
} as const;
