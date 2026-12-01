// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const MastodonConstants = {
  TOKEN_MIN_LENGTH: 16,
  TOKEN_MAX_LENGTH: 200,
  INSTANCE_MAX_LENGTH: 300,
  SCOPES_TEXT: 'read:notifications profile',
  MAX_SHOWN_SCOPES: 10,
  SCOPE_NAME_MAX_LENGTH: 40,
} as const;
