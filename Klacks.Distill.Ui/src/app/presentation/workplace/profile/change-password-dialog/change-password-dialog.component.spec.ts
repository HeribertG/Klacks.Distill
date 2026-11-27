// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { SessionService } from '../../../../application/session/session.service';
import { BundledTranslateLoader } from '../../../../testing/bundled-translate-loader.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../../testing/username-hint.testing';
import { ToastService } from '../../../toast/toast.service';
import { ChangePasswordDialogComponent } from './change-password-dialog.component';

describe('ChangePasswordDialogComponent', () => {
  let fixture: ComponentFixture<ChangePasswordDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let translate: TranslateService;

  const create = async (): Promise<void> => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [ChangePasswordDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: NgbActiveModal, useValue: activeModal },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    translate = TestBed.inject(TranslateService);
    translate.use('en');
    TestBed.inject(SessionService).passwordMinLength.set(12);
    TestBed.inject(SessionService).passwordMaxLength.set(128);
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ChangePasswordDialogComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    host = fixture.nativeElement as HTMLElement;
  };

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
  });

  const input = (id: string): HTMLInputElement => host.querySelector(`#${id}`) as HTMLInputElement;
  const alertText = (): string => (host.querySelector('#change-password-error')?.textContent ?? '').trim();
  const submitButton = (): HTMLButtonElement => host.querySelector('#change-password-submit') as HTMLButtonElement;

  const type = async (id: string, value: string): Promise<void> => {
    input(id).value = value;
    input(id).dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();
  };

  const fill = async (current: string, next: string, repeat = next): Promise<void> => {
    await type('change-password-current', current);
    await type('change-password-new', next);
    await type('change-password-repeat', repeat);
  };

  const submit = async (): Promise<void> => {
    (host.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit', { cancelable: true }));
    fixture.detectChanges();
    await fixture.whenStable();
  };

  const answer = async (status: number, headers?: Record<string, string>): Promise<void> => {
    http
      .expectOne({ method: 'POST', url: '/api/session/password' })
      .flush(null, { status, statusText: 'x', headers: headers ? new HttpHeaders(headers) : undefined });
    fixture.detectChanges();
    await fixture.whenStable();
  };

  it('refuses a new password of only spaces with its own plain message and sends nothing', async () => {
    await create();
    await fill('current-password-1', ' '.repeat(16));

    await submit();

    expect(alertText()).toBe('A password of only spaces does not work. Choose one with letters, digits or signs.');
    http.expectNone('/api/session/password');
  });

  it('treats a current password of only spaces like an empty one', async () => {
    await create();
    await fill('   ', 'new-password-long-1');

    await submit();

    expect(alertText()).toBe(translate.instant('login.error.empty'));
    http.expectNone('/api/session/password');
  });

  it('has three labelled fields with the right browser hints, the rule and the hint about other sign-ins', async () => {
    await create();

    expect(input('change-password-current').getAttribute('autocomplete')).toBe('current-password');
    expect(input('change-password-new').getAttribute('autocomplete')).toBe('new-password');
    expect(input('change-password-repeat').getAttribute('autocomplete')).toBe('new-password');
    expect(input('change-password-current').hasAttribute('ngbautofocus')).toBe(true);
    for (const id of ['change-password-current', 'change-password-new', 'change-password-repeat']) {
      expect(host.querySelector(`label[for="${id}"]`)).not.toBeNull();
    }
    expect(host.textContent).toContain('12 to 128 characters');
    expect(host.textContent).toContain('every other sign-in ends');
    expect(host.querySelector('#change-password-error')?.getAttribute('role')).toBe('alert');
  });

  it('offers password managers a hidden, read-only user name field and keeps the request body unchanged', async () => {
    await create();
    expectUsernameHint(host);
    expectPasswordManagerOptOut(host, false);
    await fill('old password', 'a brand new password');

    await submit();

    expect(http.expectOne({ method: 'POST', url: '/api/session/password' }).request.body).toEqual({
      currentPassword: 'old password',
      newPassword: 'a brand new password',
    });
  });

  it('checks the entries before sending anything', async () => {
    await create();

    await fill('', 'a brand new password');
    await submit();
    expect(alertText()).toBe('Enter your password.');

    await fill('old password', 'too short');
    await submit();
    expect(alertText()).toBe('The password must be 12 to 128 characters long.');

    await fill('old password', 'a brand new password', 'a brand new passw0rd');
    await submit();
    expect(alertText()).toBe('The two entries differ.');

    http.expectNone('/api/session/password');
  });

  it('sends the change, empties all three fields before the answer, then shows the toast and closes on 204', async () => {
    await create();
    const showSuccess = vi.spyOn(TestBed.inject(ToastService), 'showSuccess');
    await fill('old password', 'a brand new password');

    await submit();

    const request = http.expectOne({ method: 'POST', url: '/api/session/password' });
    expect(request.request.body).toEqual({ currentPassword: 'old password', newPassword: 'a brand new password' });
    const component = fixture.componentInstance;
    expect([component.current(), component.next(), component.repeat()]).toEqual(['', '', '']);
    expect(submitButton().disabled).toBe(true);
    request.flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    expect(showSuccess).toHaveBeenCalledWith('The password has been changed.');
    expect(activeModal.close).toHaveBeenCalledWith(true);
  });

  it('says the current password is wrong on 422 and keeps the dialog open', async () => {
    await create();
    await fill('wrong old', 'a brand new password');
    await submit();

    await answer(422);

    expect(alertText()).toBe('The current password is not correct.');
    expect(activeModal.close).not.toHaveBeenCalled();
    expect(submitButton().disabled).toBe(false);
    expect(input('change-password-current').value).toBe('');
  });

  it('shows the wait in minutes on 429 with Retry-After', async () => {
    await create();
    await fill('wrong old', 'a brand new password');
    await submit();

    await answer(429, { 'Retry-After': '60' });

    expect(alertText()).toBe(translate.instant('login.error.locked', { minutes: 1 }));
  });

  it.each([
    [400, 'The password must be 12 to 128 characters long.'],
    [413, 'errors.generic'],
    [0, 'errors.unreachable'],
  ])('maps status %i to its text', async (status, expected) => {
    await create();
    await fill('old password', 'a brand new password');
    await submit();

    await answer(status);

    expect(alertText()).toBe(expected.includes(' ') ? expected : translate.instant(expected));
  });

  it('dismisses on cancel', async () => {
    await create();

    (host.querySelector('#change-password-cancel') as HTMLButtonElement).click();

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
  });
});
