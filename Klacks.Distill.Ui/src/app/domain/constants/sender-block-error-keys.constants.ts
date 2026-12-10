// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const SenderBlockErrorKeys = {
  TWIN: 'settings.sender-block.error.twin',
  NOT_MAIL: 'settings.sender-block.error.not-mail',
  KNOWN_SERVICE_DOMAIN: 'notes.hide-sender.error.known-service',
  LIMIT: 'settings.sender-block.error.limit',
  RULE_NOT_FOUND: 'settings.sender-block.error.not-found',
  NOTE_NOT_FOUND: 'notes.hide-sender.error.not-found',
  RESTRICTED: 'recovery-way.restricted',
} as const;
