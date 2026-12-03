// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { UiLanguage } from '../preferences/ui-language.type';

/**
 * Body of POST /api/assistant/welcome: the interface language and, when the browser has a readable mark, the moment of the
 * last look at the dashboard (an ISO timestamp in UTC).
 */
export interface StartGreetingRequest {
  readonly language: UiLanguage;
  readonly sinceUtc?: string;
}
