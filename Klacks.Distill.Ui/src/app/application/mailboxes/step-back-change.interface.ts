// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a change of the step-back switch of an account came to.
 * @param stored - True when the API stored the switch
 * @param errorKey - i18n key of the reason it was not stored; null when it was stored, and for a 401; empty when the recovery-way
 *   toast already said it
 */
export interface StepBackChange {
  readonly stored: boolean;
  readonly errorKey: string | null;
}
