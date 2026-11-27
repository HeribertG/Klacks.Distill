// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { sessionExpiredInterceptor } from '../../../../application/session/session-expired.interceptor';
import { SessionService } from '../../../../application/session/session.service';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { inModal, modalAccessibleName, modalIsOpen, noAnimationProvider, pressEscapeInModal, renderAll } from '../../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ChangePasswordDialogComponent } from '../../../surface/change-password-dialog/change-password-dialog.component';
import { ProfilePasswordComponent } from './profile-password.component';

describe('ProfilePasswordComponent', () => {
  let fixture: ComponentFixture<ProfilePasswordComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let opened: ReturnType<typeof vi.spyOn>;
  const CURRENT = 'current-password-value';
  const NEXT = 'next-password-value-long';

  const create = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ProfilePasswordComponent],
      providers: [
        provideHttpClient(withInterceptors([sessionExpiredInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        noAnimationProvider,
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    TestBed.inject(SessionService).state.set('SignedIn');
    opened = vi.spyOn(TestBed.inject(NgbModal), 'open');
    fixture = TestBed.createComponent(ProfilePasswordComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const passwordDialog = (): ChangePasswordDialogComponent =>
    (opened.mock.results[0].value as NgbModalRef).componentInstance as ChangePasswordDialogComponent;
  const openChangePassword = async (): Promise<void> => {
    (host.querySelector('#profile-change-password') as HTMLButtonElement).click();
    await renderAll(fixture);
  };
  const typePasswords = async (): Promise<void> => {
    typeInto(inModal<HTMLInputElement>('#change-password-current'), CURRENT);
    typeInto(inModal<HTMLInputElement>('#change-password-new'), NEXT);
    typeInto(inModal<HTMLInputElement>('#change-password-repeat'), NEXT);
    await renderAll(fixture);
  };
  const sendChange = async (): Promise<void> => {
    await openChangePassword();
    await typePasswords();
    inModal<HTMLButtonElement>('#change-password-submit').click();
    await renderAll(fixture);
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.verify({ ignoreCancelled: true });
    } finally {
      vi.restoreAllMocks();
      TestBed.resetTestingModule();
    }
  });

  it('shows the tile header, a hint and the button that opens the change', async () => {
    await create();

    expect(textOf(host.querySelector('#profile-password-header'))).toBe('Change password');
    expect(textOf(host.querySelector('.password-hint'))).toBe('The password you sign in to Distill with.');
    expect(textOf(host.querySelector('#profile-change-password'))).toBe('Change password');
  });

  it('opens the change-password dialog, named by its title', async () => {
    await create();
    await openChangePassword();

    expect(opened.mock.calls[0][0]).toBe(ChangePasswordDialogComponent);
    expect(modalAccessibleName()).toBe('Change password');
  });

  it('closes with Esc while nothing runs and keeps no typed password', async () => {
    await create();
    await openChangePassword();
    await typePasswords();
    const dialog = passwordDialog();

    await pressEscapeInModal(fixture);

    expect(modalIsOpen()).toBe(false);
    expect([dialog.current(), dialog.next(), dialog.repeat()]).toEqual(['', '', '']);
  });

  it('does not close with Esc while the change runs, and cancel is off', async () => {
    await create();
    await sendChange();
    const request = http.expectOne({ method: 'POST', url: '/api/session/password' });

    await pressEscapeInModal(fixture);

    expect(modalIsOpen()).toBe(true);
    expect(inModal<HTMLButtonElement>('#change-password-cancel').disabled).toBe(true);
    request.flush(null, { status: 204, statusText: 'No Content' });
    await renderAll(fixture);
    expect(modalIsOpen()).toBe(false);
  });

  it('closes when the profile page ends, also while the change runs', async () => {
    await create();
    await sendChange();

    fixture.destroy();
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(false);
  });

  it('is closed by the session interceptor on a 401 during the change', async () => {
    await create();
    await sendChange();

    http.expectOne({ method: 'POST', url: '/api/session/password' }).flush(null, { status: 401, statusText: 'Unauthorized' });
    await renderAll(fixture);

    expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
    expect(modalIsOpen()).toBe(false);
  });
});
