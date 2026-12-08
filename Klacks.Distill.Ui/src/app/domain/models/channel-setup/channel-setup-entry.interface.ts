// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceKind } from '../mailboxes/source-kind.type';
import { ChannelUnavailableReason } from './channel-unavailable-reason.type';

export interface ChannelSetupEntry {
  readonly kind: SourceKind;
  readonly nameKey: string;
  readonly needKey: string;
  readonly helpKey: string;
  readonly available: boolean;
  readonly reason: ChannelUnavailableReason | null;
  readonly limitKey: string | null;
  readonly accounts: number;
  readonly chosen: boolean;
  readonly skipped: boolean;
  readonly done: boolean;
  readonly installable: boolean;
  readonly updateAvailable: boolean;
}
