// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { SenderBlockErrorKeys } from '../../domain/constants/sender-block-error-keys.constants';
import { SenderBlockAddService } from './sender-block-add.service';

const URL = '/api/sender-block-rules';
const BODY = { messageRefId: 'ref-1', subjectPhrase: null, wholeDomain: true };
const OK = { subjectErrorKey: null, errorKey: null, sessionEnded: false };

describe('SenderBlockAddService', () => {
  let flow: SenderBlockAddService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), SenderBlockAddService] });
    flow = TestBed.inject(SenderBlockAddService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('makes the rule with one POST and reads nothing afterwards', async () => {
    const result = firstValueFrom(flow.add(BODY));

    const post = http.expectOne(URL);
    expect(post.request.method).toBe('POST');
    expect(post.request.body).toEqual(BODY);
    post.flush({ id: 'r-1' }, { status: 201, statusText: 'Created' });

    expect(await result).toEqual(OK);
    http.expectNone(URL);
  });

  it('names the note that is gone for a 404', async () => {
    const result = firstValueFrom(flow.add(BODY));

    http.expectOne(URL).flush(null, { status: 404, statusText: 'Not Found' });

    expect((await result).errorKey).toBe(SenderBlockErrorKeys.NOTE_NOT_FOUND);
  });

  it('names a note that is no usable mail and a twin rule', async () => {
    const notMail = firstValueFrom(flow.add(BODY));
    http.expectOne(URL).flush({ errors: { MessageRefId: ['x'] } }, { status: 400, statusText: 'Bad Request' });
    expect((await notMail).errorKey).toBe(SenderBlockErrorKeys.NOT_MAIL);

    const twin = firstValueFrom(flow.add(BODY));
    http.expectOne(URL).flush({ errors: { SubjectPhrase: ['x'] } }, { status: 400, statusText: 'Bad Request' });
    expect((await twin).subjectErrorKey).toBe(SenderBlockErrorKeys.TWIN);
  });

  it('names the full list for a 409', async () => {
    const result = firstValueFrom(flow.add(BODY));

    http.expectOne(URL).flush(null, { status: 409, statusText: 'Conflict' });

    expect((await result).errorKey).toBe(SenderBlockErrorKeys.LIMIT);
  });
});
