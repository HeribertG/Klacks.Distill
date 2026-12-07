// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChannelSetupOverview } from './channel-setup-overview.interface';

export interface ChannelSetupAutoOpenAnswer {
  readonly claimed: boolean;
  readonly overview: ChannelSetupOverview | null;
}
