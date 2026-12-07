// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The section of the settings page (its fragment) the start greeting leads the owner to for each first step.
 */
import { GuidedFirstStep } from '../models/assistant/guided-first-step.type';
import { SETTINGS_ACCOUNTS_FRAGMENT, SETTINGS_AI_FRAGMENT } from './app-paths.constants';

export const FIRST_STEP_GUIDE_FRAGMENTS: Readonly<Record<GuidedFirstStep, string>> = {
  ConnectAi: SETTINGS_AI_FRAGMENT,
  ConnectSource: SETTINGS_ACCOUNTS_FRAGMENT,
};
