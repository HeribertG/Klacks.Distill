// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { assistantErrorCodeOf, isServerErrorCode } from './assistant-error-code.helper';

describe('assistantErrorCodeOf', () => {
  it('takes the code of the body for the answers before the stream', () => {
    expect(assistantErrorCodeOf(409, { code: 'TurnRunning' })).toBe('TurnRunning');
    expect(assistantErrorCodeOf(424, { code: 'NoModel' })).toBe('NoModel');
    expect(assistantErrorCodeOf(400, { code: 'InvalidRequest' })).toBe('InvalidRequest');
    expect(assistantErrorCodeOf(500, { code: 'Internal' })).toBe('Internal');
  });

  it('reads 401 as the ended session whatever the body says', () => {
    expect(assistantErrorCodeOf(401, { code: 'NoModel' })).toBe('SessionEnded');
    expect(assistantErrorCodeOf(401, null)).toBe('SessionEnded');
  });

  it('maps a refusal without a known code by its status and never uses a text', () => {
    expect(assistantErrorCodeOf(413, null)).toBe('InvalidRequest');
    expect(assistantErrorCodeOf(415, null)).toBe('InvalidRequest');
    expect(assistantErrorCodeOf(400, { code: 'Unknown' })).toBe('InvalidRequest');
    expect(assistantErrorCodeOf(403, null)).toBe('Internal');
    expect(assistantErrorCodeOf(502, 'Bad gateway')).toBe('Internal');
    expect(assistantErrorCodeOf(500, { code: 'Unreachable' })).toBe('Internal');
  });

  it('knows the nine codes of the API and not the two of the client', () => {
    expect(isServerErrorCode('PseudonymRefused')).toBe(true);
    expect(isServerErrorCode('SessionEnded')).toBe(false);
    expect(isServerErrorCode(7)).toBe(false);
  });
});
