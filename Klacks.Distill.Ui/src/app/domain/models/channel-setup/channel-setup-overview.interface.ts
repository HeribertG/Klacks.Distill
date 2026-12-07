// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceKind } from '../mailboxes/source-kind.type';
import { ChannelSetupEntry } from './channel-setup-entry.interface';
import { ChannelSetupState } from './channel-setup-state.type';

export interface ChannelSetupOverview {
  readonly state: ChannelSetupState;
  readonly aiReady: boolean;
  readonly autoOpened: boolean;
  readonly channels: readonly ChannelSetupEntry[];
  readonly open: readonly SourceKind[];
  readonly mailRouteServices: readonly string[];
}
