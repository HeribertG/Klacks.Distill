// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const MailboxLimits = {
  PASSWORD_MAX_LENGTH: 800,
  NAME_MAX_LENGTH: 200,
  ADDRESS_MAX_LENGTH: 200,
  HOST_MAX_LENGTH: 255,
  MIN_PORT: 1,
  MAX_PORT: 65535,
  DEFAULT_IMAP_PORT: 993,
} as const;
