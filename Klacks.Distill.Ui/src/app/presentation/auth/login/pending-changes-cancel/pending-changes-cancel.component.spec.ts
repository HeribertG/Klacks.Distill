// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../../testing/bundled-translate-loader.testing';
import { PendingChangesCancelComponent } from './pending-changes-cancel.component';

describe('PendingChangesCancelComponent', () => {
  let fixture: ComponentFixture<PendingChangesCancelComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let translate: TranslateService;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [PendingChangesCancelComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    translate = TestBed.inject(TranslateService);
    translate.use('en');
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PendingChangesCancelComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    host = fixture.nativeElement as HTMLElement;
  });

  afterEach(() => http.verify());

  const render = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
  };

  const openForm = async (): Promise<void> => {
    (host.querySelector('#login-cancel-pending-toggle') as HTMLButtonElement).click();
    await render();
  };

  const typeAndSubmit = async (code: string): Promise<void> => {
    const input = host.querySelector('#login-cancel-pending-code') as HTMLInputElement;
    input.value = code;
    input.dispatchEvent(new Event('input'));
    await render();
    (host.querySelector('#login-cancel-pending-form') as HTMLFormElement).dispatchEvent(new Event('submit', { cancelable: true }));
    await render();
  };

  const answer = async (status: number, headers?: Record<string, string>): Promise<void> => {
    http
      .expectOne({ method: 'POST', url: '/api/session/pending-changes/cancel' })
      .flush(null, { status, statusText: 'x', headers: headers ? new HttpHeaders(headers) : undefined });
    await render();
  };

  const message = (): string => (host.querySelector('#login-cancel-pending-message')?.textContent ?? '').trim();

  it('shows only the link until it is opened', async () => {
    expect(host.querySelector('#login-cancel-pending-toggle')?.textContent).toContain('Cancel announced changes');
    expect(host.querySelector('#login-cancel-pending-form')).toBeNull();

    await openForm();

    expect(host.querySelector('#login-cancel-pending-form')).not.toBeNull();
  });

  it('sends the code once, empties the field and says it is cancelled', async () => {
    await openForm();
    await typeAndSubmit(' 123456 ');

    const request = http.expectOne({ method: 'POST', url: '/api/session/pending-changes/cancel' });
    expect(request.request.body).toEqual({ code: '123456' });
    expect((host.querySelector('#login-cancel-pending-code') as HTMLInputElement).value).toBe('');
    request.flush(null, { status: 204, statusText: 'No Content' });
    await render();

    expect(message()).toBe(translate.instant('login.cancel-pending.done'));
  });

  it('asks for a code without sending anything', async () => {
    await openForm();
    await typeAndSubmit('   ');

    http.expectNone('/api/session/pending-changes/cancel');
    expect(message()).toBe(translate.instant('second-factor.error.code-missing'));
  });

  it.each([
    [422, 'login.cancel-pending.wrong'],
    [409, 'login.cancel-pending.not-possible'],
  ])('shows status %i by its own text', async (status, key) => {
    await openForm();
    await typeAndSubmit('654321');
    await answer(status);

    expect(message()).toBe(translate.instant(key));
  });

  it('names the wait of a lock', async () => {
    await openForm();
    await typeAndSubmit('654321');
    await answer(429, { 'Retry-After': '600' });

    expect(message()).toBe(translate.instant('login.error.locked', { minutes: 10 }));
  });
});
