// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type LinkFailureReason =
  | 'Expired'
  | 'Cancelled'
  | 'BusinessAccount'
  | 'AlreadyLinked'
  | 'NetworkRefused'
  | 'Outdated'
  | 'HelperFailed'
  | 'WrongAccount';
