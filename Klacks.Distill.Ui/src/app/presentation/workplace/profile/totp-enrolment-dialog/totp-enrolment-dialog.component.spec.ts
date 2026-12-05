// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../../testing/bundled-translate-loader.testing';
import { canLeaveTotpEnrolment, TotpEnrolmentDialogComponent } from './totp-enrolment-dialog.component';

describe('TotpEnrolmentDialogComponent', () => {
  let fixture: ComponentFixture<TotpEnrolmentDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  const ENROLMENT = {
    secret: 'GEZDGNBVGY3TQOJQ',
    otpAuthUri: 'otpauth://totp/Distill:owner?secret=GEZDGNBVGY3TQOJQ',
    expiresUtc: '2026-12-05T08:10:00Z',
    enrolmentId: null,
  };

  const refresh = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  beforeEach(async () => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [TotpEnrolmentDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: NgbActiveModal, useValue: activeModal },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(TotpEnrolmentDialogComponent);
    fixture.detectChanges();
    http.expectOne({ method: 'POST', url: '/api/session/totp/enrolment' }).flush(ENROLMENT);
    await refresh();
    host = fixture.nativeElement as HTMLElement;
  });

  afterEach(() => http.verify());

  const typeCode = async (value: string): Promise<void> => {
    const field = host.querySelector('#totp-enrolment-code') as HTMLInputElement;
    field.value = value;
    field.dispatchEvent(new Event('input'));
    await refresh();
  };
  const submit = async (): Promise<void> => {
    (host.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit', { cancelable: true }));
    await refresh();
  };

  it('shows the QR code and the key, connects only with a code, then shows the codes and closes after the confirmation', async () => {
    expect(host.querySelector('#totp-enrolment-qr svg')).not.toBeNull();
    expect(host.querySelector('#totp-enrolment-key')?.textContent?.trim()).toBe('GEZD GNBV GY3T QOJQ');
    await typeCode('123456');
    await submit();

    const confirm = http.expectOne({ method: 'POST', url: '/api/session/totp' });
    expect(confirm.request.body).toEqual({ code: '123456' });
    confirm.flush({ recoveryCodes: ['ABCDE-FGH23'] });
    await refresh();

    expect(host.querySelector('#totp-enrolment-key')).toBeNull();
    expect(host.querySelector('#recovery-codes-list')?.textContent).toContain('ABCDE-FGH23');
    expect(canLeaveTotpEnrolment(fixture.componentInstance)).toBe(false);
    (host.querySelector('#totp-enrolment-finish') as HTMLButtonElement).click();
    expect(activeModal.close).not.toHaveBeenCalled();
    (host.querySelector('#recovery-codes-saved') as HTMLInputElement).click();
    await refresh();
    (host.querySelector('#totp-enrolment-finish') as HTMLButtonElement).click();
    expect(activeModal.close).toHaveBeenCalledWith(true);
  });

  it('asks first for a current code of the connected app when the status says so, and sends it with the start', async () => {
    fixture.componentInstance.currentCodeNeeded.set(true);
    fixture.componentInstance.start();
    await refresh();

    expect(fixture.componentInstance.phase()).toBe('current');
    http.expectNone('/api/session/totp/enrolment');
    const field = host.querySelector('#totp-enrolment-current-code') as HTMLInputElement;
    field.value = '654321';
    field.dispatchEvent(new Event('input'));
    await refresh();
    await submit();

    const start = http.expectOne({ method: 'POST', url: '/api/session/totp/enrolment' });
    expect(start.request.body).toEqual({ currentCode: '654321' });
    start.flush(ENROLMENT);
    await refresh();
    expect(fixture.componentInstance.phase()).toBe('scan');
    expect(host.querySelector('#totp-enrolment-qr svg')).not.toBeNull();
  });

  it('never guesses the current-code step from a refused start', async () => {
    fixture.componentInstance.start();
    http.expectOne({ method: 'POST', url: '/api/session/totp/enrolment' }).flush(null, { status: 400, statusText: 'Bad Request' });
    await refresh();

    expect(fixture.componentInstance.phase()).toBe('failed');
  });

  it('says a wrong code and offers a new start when the waiting key expired', async () => {
    await typeCode('000000');
    await submit();
    http.expectOne('/api/session/totp').flush(null, { status: 422, statusText: 'x' });
    await refresh();
    expect(host.querySelector('#totp-enrolment-error')?.textContent?.trim()).toBe(
      'The code is wrong. Enter the current code from the app.',
    );

    await typeCode('111111');
    await submit();
    http.expectOne('/api/session/totp').flush(null, { status: 404, statusText: 'x' });
    await refresh();
    expect(host.querySelector('#totp-enrolment-key')).toBeNull();
    (host.querySelector('#totp-enrolment-restart') as HTMLButtonElement).click();
    http.expectOne({ method: 'POST', url: '/api/session/totp/enrolment' }).flush(ENROLMENT);
    await refresh();
    expect(host.querySelector('#totp-enrolment-key')).not.toBeNull();
  });
});
