// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How the settings page shows the target of the start greeting's guide: the control to focus per fragment, the card around it
 * that is highlighted, the class of the highlight and its duration. The duration also reaches the stylesheet as the custom
 * property --guide-highlight-ms, from which the pulse takes its length, so the two cannot drift apart.
 */
import { SETTINGS_ACCOUNTS_FRAGMENT, SETTINGS_AI_FRAGMENT } from '../../../domain/constants/app-paths.constants';
import { MILLISECONDS_PER_SECOND } from '../../../domain/constants/time.constants';

const HIGHLIGHT_SECONDS = 3;

export const SETTINGS_GUIDE_HIGHLIGHT_MS = HIGHLIGHT_SECONDS * MILLISECONDS_PER_SECOND;
export const SETTINGS_GUIDE_HIGHLIGHT_CLASS = 'guide-highlight';
export const SETTINGS_GUIDE_HIGHLIGHT_DURATION_PROPERTY = '--guide-highlight-ms';
export const SETTINGS_GUIDE_CARD_SELECTOR = '.card';
export const SETTINGS_GUIDE_FALLBACK_TABINDEX = '-1';
export const SETTINGS_GUIDE_TABINDEX_ATTRIBUTE = 'tabindex';
export const SETTINGS_GUIDE_MS_UNIT = 'ms';

export const SETTINGS_GUIDE_FOCUS_SELECTORS: Readonly<Partial<Record<string, string>>> = {
  [SETTINGS_AI_FRAGMENT]: 'button.add-provider',
  [SETTINGS_ACCOUNTS_FRAGMENT]: 'button.add-mailbox',
};
