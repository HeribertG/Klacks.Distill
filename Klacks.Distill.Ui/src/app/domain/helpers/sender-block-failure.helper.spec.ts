// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SenderBlockErrorKeys } from '../constants/sender-block-error-keys.constants';
import { GENERIC_ERROR_KEY, RECOVERY_WAY_HANDLED_KEY, UNREACHABLE_ERROR_KEY } from './error-key.helper';
import { senderBlockFailure } from './sender-block-failure.helper';

const problem = (...fields: string[]): unknown => ({ errors: Object.fromEntries(fields.map((field) => [field, ['The input was not valid.']])) });
const GONE = SenderBlockErrorKeys.RULE_NOT_FOUND;

describe('senderBlockFailure', () => {
  it('names a twin rule at the subject field for a 400 that names SubjectPhrase', () => {
    expect(senderBlockFailure(400, problem('SubjectPhrase'), GONE)).toEqual({
      subjectErrorKey: SenderBlockErrorKeys.TWIN,
      errorKey: null,
      sessionEnded: false,
    });
  });

  it('says the note is no usable mail for a 400 that names MessageRefId', () => {
    expect(senderBlockFailure(400, problem('MessageRefId'), GONE)).toEqual({
      subjectErrorKey: null,
      errorKey: SenderBlockErrorKeys.NOT_MAIL,
      sessionEnded: false,
    });
  });

  it('says that only the single address of a recognised service can be hidden for a 400 that names WholeDomain', () => {
    expect(senderBlockFailure(400, problem('WholeDomain'), GONE)).toEqual({
      subjectErrorKey: null,
      errorKey: SenderBlockErrorKeys.KNOWN_SERVICE_DOMAIN,
      sessionEnded: false,
    });
  });

  it('gives the generic text for a 400 without a known field', () => {
    expect(senderBlockFailure(400, problem('Other'), GONE).errorKey).toBe(GENERIC_ERROR_KEY);
    expect(senderBlockFailure(400, null, GONE).errorKey).toBe(GENERIC_ERROR_KEY);
  });

  it.each([
    [409, SenderBlockErrorKeys.LIMIT],
    [403, SenderBlockErrorKeys.RESTRICTED],
    [0, UNREACHABLE_ERROR_KEY],
    [500, GENERIC_ERROR_KEY],
    [413, GENERIC_ERROR_KEY],
    [-1, RECOVERY_WAY_HANDLED_KEY],
  ])('names the text of status %i', (status, key) => {
    expect(senderBlockFailure(status, null, GONE)).toEqual({ subjectErrorKey: null, errorKey: key, sessionEnded: false });
  });

  it('names the text the caller gives for a 404', () => {
    expect(senderBlockFailure(404, null, GONE).errorKey).toBe(SenderBlockErrorKeys.RULE_NOT_FOUND);
    expect(senderBlockFailure(404, null, SenderBlockErrorKeys.NOTE_NOT_FOUND).errorKey).toBe(SenderBlockErrorKeys.NOTE_NOT_FOUND);
  });

  it('reads the fields only for a 400', () => {
    expect(senderBlockFailure(409, problem('SubjectPhrase'), GONE).subjectErrorKey).toBeNull();
  });

  it('is silent for 401 and marks the session as ended', () => {
    expect(senderBlockFailure(401, null, GONE)).toEqual({ subjectErrorKey: null, errorKey: null, sessionEnded: true });
  });
});
