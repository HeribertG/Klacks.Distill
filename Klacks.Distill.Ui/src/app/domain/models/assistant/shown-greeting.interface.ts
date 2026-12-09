// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChannelSetupOverview } from '../channel-setup/channel-setup-overview.interface';
import { GreetingVariantValue } from '../preferences/greeting-variant-value.type';
import { StartGreetingAnswer } from './start-greeting-answer.interface';

export interface ShownGreeting {
  readonly answer: StartGreetingAnswer;
  readonly variant: GreetingVariantValue;
  readonly guideState: ChannelSetupOverview | null;
  readonly shownUtc: string;
}
