// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../../testing/bundled-translate-loader.testing';
import { RecoveryCodesDialogComponent } from './recovery-codes-dialog.component';

describe('RecoveryCodesDialogComponent', () => {
  let fixture: ComponentFixture<RecoveryCodesDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const refresh = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };
  const submit = async (): Promise<void> => {
    (host.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit', { cancelable: true }));
    await refresh();
  };

  const create = async (currentCodeNeeded: boolean): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [RecoveryCodesDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: NgbActiveModal, useValue: { close: vi.fn(), dismiss: vi.fn() } },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(RecoveryCodesDialogComponent);
    fixture.componentInstance.currentCodeNeeded.set(currentCodeNeeded);
    await refresh();
    host = fixture.nativeElement as HTMLElement;
  };

  afterEach(() => http.verify());

  it('makes new codes without a code field when the status needs none', async () => {
    await create(false);
    expect(host.querySelector('#recovery-codes-current-code')).toBeNull();
    await submit();

    const renew = http.expectOne({ method: 'POST', url: '/api/session/recovery-codes' });
    expect(renew.request.body).toBeNull();
    renew.flush({ recoveryCodes: ['ABCDE-FGH23'] });
    await refresh();
    expect(host.querySelector('#recovery-codes-list')?.textContent).toContain('ABCDE-FGH23');
  });

  it('asks for a current code when the status says so, sends it along and says a wrong one', async () => {
    await create(true);
    await submit();
    http.expectNone('/api/session/recovery-codes');
    expect(host.querySelector('#recovery-codes-error')?.textContent?.trim()).not.toBe('');

    const field = host.querySelector('#recovery-codes-current-code') as HTMLInputElement;
    field.value = '123456';
    field.dispatchEvent(new Event('input'));
    await refresh();
    await submit();

    const renew = http.expectOne({ method: 'POST', url: '/api/session/recovery-codes' });
    expect(renew.request.body).toEqual({ currentCode: '123456' });
    renew.flush(null, { status: 422, statusText: 'Unprocessable Entity' });
    await refresh();
    expect(fixture.componentInstance.errorKey()).toBe('second-factor.error.code-wrong');
    expect(fixture.componentInstance.codes()).toEqual([]);
  });
});