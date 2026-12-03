// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LinkFailureReason } from './link-failure-reason.type';
import { LinkMethod } from './link-method.type';
import { LinkPhase } from './link-phase.type';

export interface LinkStatus {
  readonly phase: LinkPhase;
  readonly display: LinkMethod | null;
  readonly data: string | null;
  readonly expiresUtc: string;
  readonly accountId: string | null;
  readonly renewed: boolean | null;
  readonly reason: LinkFailureReason | null;
}
