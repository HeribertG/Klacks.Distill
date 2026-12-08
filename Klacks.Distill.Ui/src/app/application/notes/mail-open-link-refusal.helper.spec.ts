// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { refusalOf } from './mail-open-link-refusal.helper';

const failure = (body: unknown, status = 409): HttpErrorResponse => new HttpErrorResponse({ status, error: body });

describe('refusalOf', () => {
  it.each(['MessageGone', 'Ambiguous', 'OpenLinksNotSetUp', 'OpenLinksNeedRenewal', 'GraphThrottled', 'MicrosoftAnswerRefused', 'MicrosoftAppRejected'])(
    'reads the documented kind %s',
    (kind) => {
      expect(refusalOf(failure({ kind }))).toBe(kind);
    },
  );

  it.each([
    ['an unknown name', { kind: 'SomethingNew' }],
    ['a number', { kind: 3 }],
    ['an inherited property name', { kind: 'toString' }],
    ['a body without kind', { detail: 'x' }],
    ['a null body', null],
    ['a text body', 'Conflict'],
  ])('gives null for %s', (_label, body) => {
    expect(refusalOf(failure(body))).toBeNull();
  });

  it('gives null for an error that is no HTTP error', () => {
    expect(refusalOf(new Error('boom'))).toBeNull();
    expect(refusalOf({ error: { kind: 'Ambiguous' } })).toBeNull();
  });
});
