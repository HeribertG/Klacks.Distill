// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a change of the processing mode came to.
 * @param stored - True when the API accepted the mode
 * @param errorKey - i18n key of the reason it was not stored; null when it was stored, and for a 401
 */
export interface ProcessingModeChange {
  readonly stored: boolean;
  readonly errorKey: string | null;
}
