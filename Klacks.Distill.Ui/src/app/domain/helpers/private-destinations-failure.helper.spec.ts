// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PrivateDestinationsErrorKeys } from '../constants/private-destinations-error-keys.constants';
import { GENERIC_ERROR_KEY, RECOVERY_WAY_HANDLED_KEY, UNREACHABLE_ERROR_KEY } from './error-key.helper';
import { privateDestinationsFailure } from './private-destinations-failure.helper';

const OK = { destinationErrorKey: null, portErrorKey: null, noteErrorKey: null, errorKey: null, sessionEnded: false };
const problem = (...fields: string[]): unknown => ({ errors: Object.fromEntries(fields.map((field) => [field, ['The input was not valid.']])) });

describe('privateDestinationsFailure', () => {
  it('names the text to check for the key Destination of a 400', () => {
    expect(privateDestinationsFailure(400, problem('Destination'))).toEqual({ ...OK, destinationErrorKey: PrivateDestinationsErrorKeys.DESTINATION });
  });

  it.each([
    ['Port', PrivateDestinationsErrorKeys.PORT],
    ['PortRequired', PrivateDestinationsErrorKeys.PORT_REQUIRED],
  ])('names the port for the key %s of a 400', (field, key) => {
    expect(privateDestinationsFailure(400, problem(field))).toEqual({ ...OK, portErrorKey: key });
  });

  it('names the note for the key Note of a 400', () => {
    expect(privateDestinationsFailure(400, problem('Note'))).toEqual({ ...OK, noteErrorKey: PrivateDestinationsErrorKeys.NOTE });
  });

  it.each([
    ['Network', PrivateDestinationsErrorKeys.NETWORK],
    ['NetworkNotPrivate', PrivateDestinationsErrorKeys.NOT_PRIVATE],
    ['NetworkNeverApprovable', PrivateDestinationsErrorKeys.NEVER_APPROVABLE],
    ['NetworkTaken', PrivateDestinationsErrorKeys.TAKEN],
  ])('names the whole card for the key %s of a 400', (field, key) => {
    expect(privateDestinationsFailure(400, problem(field))).toEqual({ ...OK, errorKey: key });
  });

  it('names the port, the note and the address at once when the API names them together', () => {
    expect(privateDestinationsFailure(400, problem('NetworkTaken', 'Note', 'Port'))).toEqual({
      ...OK,
      portErrorKey: PrivateDestinationsErrorKeys.PORT,
      noteErrorKey: PrivateDestinationsErrorKeys.NOTE,
      errorKey: PrivateDestinationsErrorKeys.TAKEN,
    });
  });

  it('gives the generic text for a 400 without a known key', () => {
    expect(privateDestinationsFailure(400, problem('Other'))).toEqual({ ...OK, errorKey: GENERIC_ERROR_KEY });
    expect(privateDestinationsFailure(400, null)).toEqual({ ...OK, errorKey: GENERIC_ERROR_KEY });
  });

  it.each([
    ['LimitReached', PrivateDestinationsErrorKeys.LIMIT],
    ['NotAvailableInLocalMode', PrivateDestinationsErrorKeys.LOCAL_MODE],
    ['SomethingNew', GENERIC_ERROR_KEY],
    ['constructor', GENERIC_ERROR_KEY],
  ])('reads the result %s of a 409', (result, key) => {
    expect(privateDestinationsFailure(409, { result })).toEqual({ ...OK, errorKey: key });
  });

  it('gives the generic text for a 409 without a result, and reads the result only for a 409', () => {
    expect(privateDestinationsFailure(409, null).errorKey).toBe(GENERIC_ERROR_KEY);
    expect(privateDestinationsFailure(500, { result: 'LimitReached' }).errorKey).toBe(GENERIC_ERROR_KEY);
  });

  it('names the lock of the IT for a 403 with the title providerSettingsLocked, and no other 403', () => {
    expect(privateDestinationsFailure(403, { title: 'providerSettingsLocked' })).toEqual({ ...OK, errorKey: PrivateDestinationsErrorKeys.LOCKED });
    expect(privateDestinationsFailure(403, { title: 'Forbidden' }).errorKey).toBe(GENERIC_ERROR_KEY);
    expect(privateDestinationsFailure(403, null).errorKey).toBe(GENERIC_ERROR_KEY);
    expect(privateDestinationsFailure(400, { title: 'providerSettingsLocked' }).errorKey).toBe(GENERIC_ERROR_KEY);
  });

  it.each([
    [404, PrivateDestinationsErrorKeys.NOT_FOUND],
    [0, UNREACHABLE_ERROR_KEY],
    [500, GENERIC_ERROR_KEY],
    [-1, RECOVERY_WAY_HANDLED_KEY],
  ])('names the text of status %i', (status, key) => {
    expect(privateDestinationsFailure(status, null)).toEqual({ ...OK, errorKey: key });
  });

  it('reads the keys only for a 400', () => {
    expect(privateDestinationsFailure(404, problem('Port')).portErrorKey).toBeNull();
  });

  it('is silent for 401 and marks the session as ended', () => {
    expect(privateDestinationsFailure(401, null)).toEqual({ ...OK, sessionEnded: true });
  });
});
