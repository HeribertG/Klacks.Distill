// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type MisskeyAuthorisationState =
  | 'pending'
  | 'created'
  | 'renewed'
  | 'expired'
  | 'alreadyExists'
  | 'wrongAccount'
  | 'missingPermission'
  | 'rateLimited'
  | 'failed';
