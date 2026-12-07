// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { BrowserPasskeyService } from '../../../infrastructure/webauthn/browser-passkey.service';
import { SessionService } from '../../../application/session/session.service';
import { StepUpDialogComponent } from './step-up-dialog.component';

describe('StepUpDialogComponent', () => {
  let fixture: ComponentFixture<StepUpDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };

  const create = async (totpEnabled: boolean, passkeyCount = 0, passkeyOnly = false, passkeysEnabled = false): Promise<void> => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [StepUpDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: NgbActiveModal, useValue: activeModal },
        { provide: BrowserPasskeyService, useValue: { supported: () => true, get: vi.fn(), create: vi.fn() } },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(SessionService).passkeysEnabled.set(passkeysEnabled);
    fixture = TestBed.createComponent(StepUpDialogComponent);
    fixture.componentInstance.passkeyOnly.set(passkeyOnly);
    fixture.detectChanges();
    http
      .expectOne({ method: 'GET', url: '/api/session/second-factor' })
      .flush({ totpEnabled, totpEnrolledUtc: null, recoveryCodesLeft: 0, canDisable: true, replaceNeedsCurrentCode: true, passkeyCount });
    fixture.detectChanges();
    await fixture.whenStable();
    host = fixture.nativeElement as HTMLElement;
  };

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
  });

  const input = (id: string): HTMLInputElement => host.querySelector(`#${id}`) as HTMLInputElement;
  const alertText = (): string => (host.querySelector('#step-up-error')?.textContent ?? '').trim();
  const type = async (id: string, value: string): Promise<void> => {
    input(id).value = value;
    input(id).dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();
  };
  const submit = async (): Promise<void> => {
    (host.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit', { cancelable: true }));
    fixture.detectChanges();
    await fixture.whenStable();
  };

  it('asks for the password and the app code, sends both and closes with true', async () => {
    await create(true);
    await type('step-up-password', 'correct horse battery');
    await type('step-up-code', '123456');

    await submit();

    const request = http.expectOne({ method: 'POST', url: '/api/session/step-up' });
    expect(request.request.body).toEqual({ password: 'correct horse battery', totpCode: '123456' });
    expect(input('step-up-password').value).toBe('');
    request.flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    await fixture.whenStable();
    expect(activeModal.close).toHaveBeenCalledWith(true);
  });

  it('asks for the password alone without an authenticator', async () => {
    await create(false);
    expect(host.querySelector('#step-up-code')).toBeNull();
    await type('step-up-password', 'correct horse battery');

    await submit();

    expect(http.expectOne('/api/session/step-up').request.body).toEqual({ password: 'correct horse battery' });
  });

  it('says that the password or code is wrong on 422 and stays open', async () => {
    await create(true);
    await type('step-up-password', 'wrong');
    await type('step-up-code', '000000');
    await submit();

    http.expectOne('/api/session/step-up').flush(null, { status: 422, statusText: 'x' });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(alertText()).toBe('The password or the code is wrong.');
    expect(activeModal.close).not.toHaveBeenCalled();
  });

  it('shows the code field when the API says the code is missing (400)', async () => {
    await create(false);
    await type('step-up-password', 'correct horse battery');
    await submit();

    http.expectOne('/api/session/step-up').flush(null, { status: 400, statusText: 'x' });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(host.querySelector('#step-up-code')).not.toBeNull();
    expect(alertText()).toBe('Also enter the code from the authenticator app.');
  });

  it('shows the wait on 429', async () => {
    await create(true);
    await type('step-up-password', 'x');
    await type('step-up-code', '123456');
    await submit();

    http.expectOne('/api/session/step-up').flush(null, { status: 429, statusText: 'x', headers: { 'Retry-After': '600' } });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(alertText()).toContain('10 min');
  });

  it('offers the passkey beside the password when the owner has one', async () => {
    await create(true, 1);

    expect(host.querySelector('#step-up-passkey')).not.toBeNull();
    expect(host.querySelector('#step-up-password')).not.toBeNull();
  });

  it('asks for the passkey only when only a passkey is accepted, and says so when there is none', async () => {
    await create(true, 1, true);
    expect(host.querySelector('#step-up-password')).toBeNull();
    expect(host.querySelector('#step-up-submit')).toBeNull();
    expect(host.querySelector('#step-up-passkey')).not.toBeNull();
    TestBed.resetTestingModule();

    await create(true, 0, true);
    expect(host.querySelector('#step-up-passkey')).toBeNull();
    expect((host.querySelector('#step-up-hint')?.textContent ?? '').trim()).toContain('First set up a passkey');
  });

  it('asks an owner of the internet mode without the app for the passkey only, never for the password alone', async () => {
    await create(false, 1, false, true);

    expect(host.querySelector('#step-up-password')).toBeNull();
    expect(host.querySelector('#step-up-submit')).toBeNull();
    expect(host.querySelector('#step-up-passkey')).not.toBeNull();
    expect((host.querySelector('#step-up-hint')?.textContent ?? '').trim()).toContain('No authenticator app is connected');
    await submit();
    http.expectNone('/api/session/step-up');
  });
});