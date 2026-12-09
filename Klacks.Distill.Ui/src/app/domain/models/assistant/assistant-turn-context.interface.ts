// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a question sends besides its text: the id of the open action card it may confirm (null when none is open), the page
 * language, in which Distill writes its fixed card lines, and whether the turn is the help the guide asks for where a setup
 * playbook ends (such a turn confirms no card).
 */
import { UiLanguage } from '../preferences/ui-language.type';

export interface AssistantTurnContext {
  readonly confirmsPendingId: string | null;
  readonly language: UiLanguage;
  readonly setupHelp: boolean;
}
