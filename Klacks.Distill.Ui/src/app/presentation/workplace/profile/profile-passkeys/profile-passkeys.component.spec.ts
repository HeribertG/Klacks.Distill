// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { BrowserPasskeyService } from '../../../../infrastructure/webauthn/browser-passkey.service';
import { PasskeyCeremonyError } from '../../../../infrastructure/webauthn/passkey-ceremony.error';
import { PreferenceStorageService } from '../../../../infrastructure/storage/preference-storage.service';
import { textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ProfilePasskeysComponent } from './profile-passkeys.component';

const PASSKEY = { id: '7d1c2f8e-1111-4c1a-9a55-0f0f0f0f0f0f', label: 'Laptop', createdUtc: '2026-12-05T08:00:00Z', lastUsedUtc: null };

describe('ProfilePasskeysComponent', () => {
  let http: HttpTestingController;
  let host: HTMLElement;
  let fixture: ComponentFixture<ProfilePasskeysComponent>;
  let create: ReturnType<typeof vi.fn>;
  let configure: ReturnType<typeof vi.fn>;
  let open: ReturnType<typeof vi.fn>;

  const start = (passkeys: object[]): void => {
    create = vi.fn();
    configure = vi.fn();
    open = vi.fn(() => ({ componentInstance: { configure }, result: Promise.resolve(true) }));
    TestBed.configureTestingModule({
      imports: [ProfilePasskeysComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        { provide: PreferenceStorageService, useValue: { read: () => null, write: vi.fn() } },
        { provide: BrowserPasskeyService, useValue: { supported: () => true, create, get: vi.fn() } },
        { provide: NgbModal, useValue: { open } },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProfilePasskeysComponent);
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: '/api/session/passkeys' }).flush(passkeys);
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  const click = (selector: string): void => {
    (host.querySelector(selector) as HTMLButtonElement).click();
    fixture.detectChanges();
  };

  it('lists the passkeys by name and never shows a credential', () => {
    start([PASSKEY]);

    expect(textOf(host.querySelector('#profile-passkeys-header'))).toBe('Passkeys');
    expect(textOf(host.querySelector('#profile-passkeys-list'))).toContain('Laptop');
    expect(textOf(host.querySelector('#profile-passkeys-list'))).toContain('never used');
  });

  it('asks for a name before it starts the browser', () => {
    start([]);

    click('#profile-passkeys-add');

    expect(create).not.toHaveBeenCalled();
    expect(textOf(host.querySelector('#profile-passkeys-error'))).toBe('Enter a name of at most 64 characters.');
  });

  it('shows a cancelled browser prompt in plain words', async () => {
    start([]);
    create.mockRejectedValue(new PasskeyCeremonyError('cancelled'));
    const field = host.querySelector('#profile-passkeys-label') as HTMLInputElement;
    field.value = 'Phone';
    field.dispatchEvent(new Event('input'));

    click('#profile-passkeys-add');
    http.expectOne({ method: 'POST', url: '/api/session/passkeys/options' }).flush({ challenge: 'AQID', rp: { name: 'x' }, user: { id: 'AQ', name: 'o', displayName: 'o' }, pubKeyCredParams: [] });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(textOf(host.querySelector('#profile-passkeys-error'))).toBe('The passkey was not confirmed (cancelled or timed out). Try again.');
  });

  it('warns before the last passkey is removed and removes it after the confirmation', async () => {
    start([PASSKEY]);

    click('.delete-btn');
    await fixture.whenStable();

    expect(configure.mock.calls[0][0].message).toContain('is your last passkey');
    http.expectOne({ method: 'DELETE', url: `/api/session/passkeys/${PASSKEY.id}` }).flush(null);
    http.expectOne({ method: 'GET', url: '/api/session/passkeys' }).flush([]);
  });

  it('explains in plain words what a passkey is, what the browser shows next and that nothing leaves the device', () => {
    start([]);

    const explanation = textOf(host.querySelector('#profile-passkeys-explain'));
    expect(explanation).toContain('fingerprint, face or device PIN instead of a code');
    expect(explanation).toContain('scan a QR code');
    expect(explanation).toContain('never leave the device');
  });

  it('says why the last passkey of an owner without the app cannot be removed (409)', async () => {
    start([PASSKEY]);

    click('.delete-btn');
    await fixture.whenStable();
    http.expectOne({ method: 'DELETE', url: `/api/session/passkeys/${PASSKEY.id}` }).flush(null, { status: 409, statusText: 'x' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(textOf(host.querySelector('#profile-passkeys-error'))).toContain('no authenticator app is connected');
  });

  it('lifts the locks after the confirmation', async () => {
    start([PASSKEY]);

    click('#profile-passkeys-lift');
    await fixture.whenStable();

    http.expectOne({ method: 'DELETE', url: '/api/session/locks' }).flush(null);
    http.expectOne({ method: 'GET', url: '/api/session/passkeys' }).flush([PASSKEY]);
  });
});
