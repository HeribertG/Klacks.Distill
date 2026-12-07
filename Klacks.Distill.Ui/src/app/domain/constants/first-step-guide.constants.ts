// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Where the start greeting leads the owner for a first step: the section of the settings page (its fragment) and the control in it
 * that gets the focus, plus the class and the duration of the short highlight of the card that holds the control.
 */
import { FirstStepGuideTarget } from '../models/assistant/first-step-guide-target.interface';
import { GuidedFirstStep } from '../models/assistant/guided-first-step.type';
import { SETTINGS_ACCOUNTS_FRAGMENT, SETTINGS_AI_FRAGMENT } from './app-paths.constants';
import { MILLISECONDS_PER_SECOND } from './time.constants';

const HIGHLIGHT_SECONDS = 3;

export const FIRST_STEP_GUIDE_HIGHLIGHT_MS = HIGHLIGHT_SECONDS * MILLISECONDS_PER_SECOND;
export const FIRST_STEP_GUIDE_HIGHLIGHT_CLASS = 'guide-highlight';
export const FIRST_STEP_GUIDE_CARD_SELECTOR = '.card';

export const FIRST_STEP_GUIDE_TARGETS: Readonly<Record<GuidedFirstStep, FirstStepGuideTarget>> = {
  ConnectAi: { fragment: SETTINGS_AI_FRAGMENT, focusSelector: 'button.add-provider' },
  ConnectSource: { fragment: SETTINGS_ACCOUNTS_FRAGMENT, focusSelector: 'button.add-mailbox' },
};
