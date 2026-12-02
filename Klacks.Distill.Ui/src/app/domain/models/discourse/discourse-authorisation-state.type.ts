// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type DiscourseAuthorisationState =
  | 'pending'
  | 'created'
  | 'renewed'
  | 'denied'
  | 'expired'
  | 'alreadyExists'
  | 'wrongAccount'
  | 'scopeNotAllowed'
  | 'rateLimited'
  | 'failed';
