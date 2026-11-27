// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What saving the name and the icon of an account came to.
 * @param stored - True when the API accepted every part that was sent
 * @param errorKey - i18n key of the reason it was not stored; null when it was stored, and for a 401
 */
export interface AccountAppearanceSave {
  readonly stored: boolean;
  readonly errorKey: string | null;
}
