// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { GreetingDaypart } from './greeting-daypart.type';
import { GreetingFallbackReason } from './greeting-fallback-reason.type';
import { StartGreetingFacts } from './start-greeting-facts.interface';
import { StartGreetingKind } from './start-greeting-kind.type';
import { StartGreetingSource } from './start-greeting-source.type';
import { StartGreetingTokens } from './start-greeting-tokens.interface';

export interface StartGreetingAnswer {
  readonly kind: StartGreetingKind;
  readonly source: StartGreetingSource;
  readonly text: string | null;
  readonly daypart: GreetingDaypart;
  readonly facts: StartGreetingFacts;
  readonly fallbackReason: GreetingFallbackReason | null;
  readonly tokens: StartGreetingTokens;
  readonly day: string;
}
