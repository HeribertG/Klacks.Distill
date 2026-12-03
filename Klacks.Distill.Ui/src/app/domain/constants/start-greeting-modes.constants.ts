// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { StartGreetingMode } from '../models/settings/start-greeting-mode.type';

export interface StartGreetingModeOption {
  readonly mode: StartGreetingMode;
  readonly labelKey: string;
}

export const START_GREETING_MODE_OPTIONS: readonly StartGreetingModeOption[] = [
  { mode: 'Model', labelKey: 'ai-settings.general.greeting.model' },
  { mode: 'TemplateOnly', labelKey: 'ai-settings.general.greeting.template' },
  { mode: 'Off', labelKey: 'ai-settings.general.greeting.off' },
];
