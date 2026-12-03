// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a question sends besides its text: the id of the open action card it may confirm (null when none is open) and the page
 * language, in which Distill writes its fixed card lines.
 */
import { UiLanguage } from '../preferences/ui-language.type';

export interface AssistantTurnContext {
  readonly confirmsPendingId: string | null;
  readonly language: UiLanguage;
}
