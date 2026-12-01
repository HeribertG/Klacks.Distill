// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Opens a blank tab for an open link resolved on request; called synchronously inside the click, so the browser treats it as
 * the user's own action. Returns null when the browser blocked it. Replaced in tests.
 */
import { InjectionToken } from '@angular/core';
import { OpenedTab } from '../../../domain/models/notes/opened-tab.interface';

const BLANK_PAGE = '';
const NEW_TAB = '_blank';

export const OPEN_TAB = new InjectionToken<() => OpenedTab | null>('OPEN_TAB', {
  providedIn: 'root',
  factory: () => () => globalThis.open(BLANK_PAGE, NEW_TAB),
});
