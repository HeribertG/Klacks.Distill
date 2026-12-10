// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MailboxTestOutcome } from './mailbox-test-outcome.interface';

/**
 * What a change of the connection settings came to. The API tests the new settings first and stores them only when the test
 * connected; outcome is that test. When the API refused the request, errorKey says why (null for a 401, which the sign-in page
 * takes over, an empty key when the recovery way already said so) and outcome is null.
 * @param saved - True when the new settings are stored
 * @param errorKey - i18n key of the reason the request was refused
 * @param outcome - The test of the new settings, null when the request was refused
 */
export interface MailboxConnectionSave {
  readonly saved: boolean;
  readonly errorKey: string | null;
  readonly outcome: MailboxTestOutcome | null;
}
