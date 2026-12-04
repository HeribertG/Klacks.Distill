// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { SessionService } from '../../../../application/session/session.service';
import { OwnerDevice } from '../../../../domain/models/session/owner-device.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { noAnimationProvider } from '../../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { ToastService } from '../../../toast/toast.service';
import { ProfileDevicesComponent } from './profile-devices.component';

const DEVICES_URL = '/api/session/devices';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const LAPTOP: OwnerDevice = {
  id: '11111111-1111-1111-1111-111111111111',
  platform: 'Windows',
  browser: 'Edge',
  authMethod: 'Password',
  createdUtc: '2026-12-05T08:00:00Z',
  lastSeenUtc: '2026-12-05T09:00:00Z',
  createdIp: '203.0.113.7',
  current: true,
};
const PHONE: OwnerDevice = {
  ...LAPTOP,
  id: '22222222-2222-2222-2222-222222222222',
  platform: 'IPhone',
  browser: 'Safari',
  createdIp: null,
  current: false,
};
const ODD: OwnerDevice = { ...PHONE, id: '33333333-3333-3333-3333-333333333333', platform: 'Unknown', browser: 'Other' };

describe('ProfileDevicesComponent', () => {
  let fixture: ComponentFixture<ProfileDevicesComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let navigate: ReturnType<typeof vi.spyOn>;

  const create = async (devices: readonly OwnerDevice[] = [LAPTOP, PHONE]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ProfileDevicesComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), noAnimationProvider],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    TestBed.inject(SessionService).state.set('SignedIn');
    fixture = TestBed.createComponent(ProfileDevicesComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne({ method: 'GET', url: DEVICES_URL }).flush(devices);
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.device'));
  const signOutIn = (row: HTMLElement): HTMLButtonElement => row.querySelector('button.sign-out-device') as HTMLButtonElement;
  const everywhere = (): HTMLButtonElement => host.querySelector('#profile-devices-everywhere') as HTMLButtonElement;
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);
  const mockModal = (result: Promise<unknown>) => {
    const configure = vi.fn();
    const open = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return { open, configure };
  };
  const afterClick = async (): Promise<void> => {
    await settle(fixture);
    await Promise.resolve();
    await settle(fixture);
  };

  afterEach(() => {
    try {
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
      vi.restoreAllMocks();
    }
  });

  it('lists every device by type and browser, marks this one and names an unknown device in plain words', async () => {
    await create([LAPTOP, PHONE, ODD]);

    expect(textOf(host.querySelector('#profile-devices-header'))).toBe('Signed-in devices');
    const [laptop, phone, odd] = rows();
    expect(textOf(laptop.querySelector('.device-name'))).toBe('Windows · Edge (this device)');
    expect(textOf(laptop.querySelector('.device-detail'))).toContain('203.0.113.7');
    expect(textOf(phone.querySelector('.device-name'))).toBe('iPhone · Safari');
    expect(textOf(odd.querySelector('.device-name'))).toBe('Unknown device · other browser');
    expect(signOutIn(phone).getAttribute('aria-label')).toBe('Sign out this device');
  });

  it('signs out another device without a question, reloads the list and stays on the page', async () => {
    await create();

    signOutIn(rows()[1]).click();
    await settle(fixture);
    http.expectOne({ method: 'DELETE', url: `${DEVICES_URL}/${PHONE.id}` }).flush(null, NO_CONTENT);
    http.expectOne({ method: 'GET', url: DEVICES_URL }).flush([LAPTOP]);
    await settle(fixture);

    expect(rows().length).toBe(1);
    expect(toastTexts()).toContain('The device is signed out.');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('signing out this device marks the session ended and opens the sign-in page', async () => {
    await create();

    signOutIn(rows()[0]).click();
    await settle(fixture);
    http.expectOne({ method: 'DELETE', url: `${DEVICES_URL}/${LAPTOP.id}` }).flush(null, NO_CONTENT);
    await settle(fixture);

    expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
    expect(navigate).toHaveBeenCalledWith('/login');
  });

  it('shows a refusal of a device that is already gone and reloads the list', async () => {
    await create();

    signOutIn(rows()[1]).click();
    await settle(fixture);
    http.expectOne({ method: 'DELETE', url: `${DEVICES_URL}/${PHONE.id}` }).flush(null, { status: 404, statusText: 'Not Found' });
    http.expectOne({ method: 'GET', url: DEVICES_URL }).flush([LAPTOP]);
    await settle(fixture);

    expect(textOf(host.querySelector('#profile-devices-error'))).toBe('This sign-in no longer exists. The list has been reloaded.');
  });

  it('asks before signing out everywhere and then opens the sign-in page', async () => {
    await create();
    const { open, configure } = mockModal(Promise.resolve(true));

    everywhere().click();
    await afterClick();
    http.expectOne({ method: 'DELETE', url: DEVICES_URL }).flush(null, NO_CONTENT);
    await settle(fixture);

    expect(open.mock.calls[0][0]).toBe(ConfirmDialogComponent);
    expect(configure).toHaveBeenCalledWith(expect.objectContaining({ titleKey: 'profile.devices.everywhere', confirmKey: 'profile.devices.everywhere' }));
    expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
    expect(navigate).toHaveBeenCalledWith('/login');
  });

  it('sends nothing when the question is cancelled', async () => {
    await create();
    mockModal(Promise.reject(new Error('dismissed')));

    everywhere().click();
    await afterClick();

    http.expectNone({ method: 'DELETE', url: DEVICES_URL });
    expect(everywhere().disabled).toBe(false);
  });
});
