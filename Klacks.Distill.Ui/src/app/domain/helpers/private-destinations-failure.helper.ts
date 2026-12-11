// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads a refused call of the approved private destinations into the texts the card shows. A 400 is told apart by the keys the API
 * names in the "errors" of its problem details (only the key is read, never a text): Destination belongs to the field with the
 * text to check, Port and PortRequired to the port, Note to the note, and Network, NetworkNotPrivate, NetworkNeverApprovable and
 * NetworkTaken to the whole card (the first of them in this order when several are named); a 400 that names none gets the generic
 * text. A 403 with the title "providerSettingsLocked" means the IT of the company locked these settings, a 409 names its reason
 * in the field "result" (the list is full, or Distill runs on the owner's own computer), 404 means the entry no longer exists,
 * status 0 that Distill does not answer, any other status the generic text. A 401 gives no text and marks the session as ended,
 * because the session interceptor opens the sign-in page.
 * @param status - HTTP status, 0 when the API was not reachable
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { HttpStatus } from '../constants/http-status.constants';
import { PrivateDestinationRefusalResult } from '../constants/private-destinations.constants';
import { PrivateDestinationsErrorKeys } from '../constants/private-destinations-error-keys.constants';
import { PrivateDestinationWriteResult } from '../models/private-destinations/private-destination-write-result.interface';
import { errorKeyFor } from './error-key.helper';
import { mcpRefusalResultOf } from './mcp-error-key.helper';
import { hasProblemDetailsKey } from './problem-details-key.helper';
import { providerLockErrorKey } from './provider-lock-error-key.helper';

const DESTINATION_FIELD = 'Destination';
const NOTE_FIELD = 'Note';

const PORT_FIELD_KEYS: readonly (readonly [string, string])[] = [
  ['Port', PrivateDestinationsErrorKeys.PORT],
  ['PortRequired', PrivateDestinationsErrorKeys.PORT_REQUIRED],
];

const NETWORK_FIELD_KEYS: readonly (readonly [string, string])[] = [
  ['Network', PrivateDestinationsErrorKeys.NETWORK],
  ['NetworkNotPrivate', PrivateDestinationsErrorKeys.NOT_PRIVATE],
  ['NetworkNeverApprovable', PrivateDestinationsErrorKeys.NEVER_APPROVABLE],
  ['NetworkTaken', PrivateDestinationsErrorKeys.TAKEN],
];

const CONFLICT_KEYS: Readonly<Record<string, string>> = {
  [PrivateDestinationRefusalResult.LIMIT_REACHED]: PrivateDestinationsErrorKeys.LIMIT,
  [PrivateDestinationRefusalResult.NOT_AVAILABLE_IN_LOCAL_MODE]: PrivateDestinationsErrorKeys.LOCAL_MODE,
};

const STATUS_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: PrivateDestinationsErrorKeys.NOT_FOUND,
};

export const PRIVATE_DESTINATION_WRITE_OK: PrivateDestinationWriteResult = {
  destinationErrorKey: null,
  portErrorKey: null,
  noteErrorKey: null,
  errorKey: null,
  sessionEnded: false,
};

const firstNamed = (body: unknown, fieldKeys: readonly (readonly [string, string])[]): string | null =>
  fieldKeys.find(([field]) => hasProblemDetailsKey(body, field))?.[1] ?? null;

const conflictKey = (body: unknown): string | null => {
  const result = mcpRefusalResultOf(body);
  return result !== null && Object.hasOwn(CONFLICT_KEYS, result) ? CONFLICT_KEYS[result] : null;
};

export function privateDestinationsFailure(status: number, body: unknown): PrivateDestinationWriteResult {
  if (status === HttpStatus.UNAUTHORIZED) return { ...PRIVATE_DESTINATION_WRITE_OK, sessionEnded: true };
  if (providerLockErrorKey(status, body) !== null) return { ...PRIVATE_DESTINATION_WRITE_OK, errorKey: PrivateDestinationsErrorKeys.LOCKED };
  if (status === HttpStatus.BAD_REQUEST) {
    const destinationErrorKey = hasProblemDetailsKey(body, DESTINATION_FIELD) ? PrivateDestinationsErrorKeys.DESTINATION : null;
    const portErrorKey = firstNamed(body, PORT_FIELD_KEYS);
    const noteErrorKey = hasProblemDetailsKey(body, NOTE_FIELD) ? PrivateDestinationsErrorKeys.NOTE : null;
    const errorKey = firstNamed(body, NETWORK_FIELD_KEYS);
    if (destinationErrorKey !== null || portErrorKey !== null || noteErrorKey !== null || errorKey !== null) {
      return { ...PRIVATE_DESTINATION_WRITE_OK, destinationErrorKey, portErrorKey, noteErrorKey, errorKey };
    }
  }
  const named = status === HttpStatus.CONFLICT ? conflictKey(body) : null;
  return { ...PRIVATE_DESTINATION_WRITE_OK, errorKey: named ?? errorKeyFor(status, STATUS_KEYS) };
}
