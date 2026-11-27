// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns a connection test answer, or the failure of the test request, into what the page shows. A kind this UI does not
 * know gets the general failure text and never counts as working.
 * @param result - Answer of POST /api/source-accounts/{id}/test
 * @param key - i18n key of a failed test request
 */
import { ConnectionTestResult } from '../../domain/models/mailboxes/connection-test-result.interface';
import { CONNECTED_WITHOUT_COUNT_KEY, CONNECTION_TEST_KEYS, UNKNOWN_KIND_KEY } from './mailbox-text-keys.constants';
import { MailboxTestOutcome } from './mailbox-test-outcome.interface';

export function toOutcome(result: ConnectionTestResult): MailboxTestOutcome {
  if (!Object.hasOwn(CONNECTION_TEST_KEYS, result.kind)) {
    return failureOutcome(UNKNOWN_KIND_KEY);
  }
  const key = result.kind === 'Connected' && result.messageCount === null ? CONNECTED_WITHOUT_COUNT_KEY : CONNECTION_TEST_KEYS[result.kind];
  return { key, ok: result.ok, messageCount: result.messageCount };
}

export function failureOutcome(key: string): MailboxTestOutcome {
  return { key, ok: false, messageCount: null };
}
