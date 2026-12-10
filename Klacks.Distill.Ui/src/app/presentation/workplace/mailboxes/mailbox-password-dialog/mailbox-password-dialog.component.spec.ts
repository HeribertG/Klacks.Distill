// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { SECRET_KEY, settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../../testing/username-hint.testing';
import { ToastService } from '../../../toast/toast.service';
import { MailboxPasswordDialogComponent } from './mailbox-password-dialog.component';

const NO_CONTENT = { status: 204, statusText: 'No Content' };
const PUT = '/api/source-accounts/a-1/password';
const TEST = '/api/source-accounts/a-1/test';
const LIST = '/api/source-accounts';

describe('MailboxPasswordDialogComponent', () => {
  let fixture: ComponentFixture<MailboxPasswordDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let page: MailboxesPageService;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let busyWhenLeaving: boolean | null;

  const open = async (displayName = 'Privat', userName = 'ich@example.org', mailHost = 'imap.example.org'): Promise<void> => {
    busyWhenLeaving = null;
    const leave = (): void => {
      busyWhenLeaving = fixture.componentInstance.busy();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [MailboxPasswordDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        MailboxesPageService,
        { provide: NgbActiveModal, useValue: activeModal },
        englishTranslation(),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    page = TestBed.inject(MailboxesPageService);
    fixture = TestBed.createComponent(MailboxPasswordDialogComponent);
    fixture.componentInstance.configure({ accountId: 'a-1', displayName, userName, host: mailHost });
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const passwordField = (): HTMLInputElement => field<HTMLInputElement>('mailbox-password');
  const submitButton = (): HTMLButtonElement => field<HTMLButtonElement>('mailbox-password-submit');
  const cancelButton = (): HTMLButtonElement => field<HTMLButtonElement>('mailbox-password-cancel');
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));
  const statusText = (): string => textOf(host.querySelector('[role="status"]'));
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);
  const submit = async (): Promise<void> => {
    submitButton().click();
    await settle(fixture);
  };
  const typeSecret = async (): Promise<void> => {
    typeInto(passwordField(), SECRET_KEY);
    await settle(fixture);
  };
  const put = (): TestRequest => http.expectOne({ method: 'PUT', url: PUT });
  const test = (): TestRequest => http.expectOne({ method: 'POST', url: TEST });
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };

  afterEach(() => http.verify({ ignoreCancelled: true }));

  describe('the hint of the provider', () => {
    it('says next to the field what the provider of the mail server wants, with its help pages, and names it for the field', async () => {
      await open('Privat', 'ich@gmx.net', 'imap.gmx.net');

      expect(textOf(host.querySelector('#mailbox-password-provider-hint'))).toContain('IMAP');
      const links = Array.from(host.querySelectorAll<HTMLAnchorElement>('#mailbox-password-provider-hint a'));
      expect(links.map((link) => link.getAttribute('href'))).toEqual([
        'https://hilfe.gmx.net/pop-imap/einschalten.html',
        'https://hilfe.gmx.net/sicherheit/2fa/anwendungsspezifisches-passwort.html',
      ]);
      expect(passwordField().getAttribute('aria-describedby')).toContain('mailbox-password-provider-hint');
    });

    it('shows no provider hint for a mail server without one', async () => {
      await open();

      expect(host.querySelector('#mailbox-password-provider-hint')).toBeNull();
      expect(passwordField().getAttribute('aria-describedby')).not.toContain('mailbox-password-provider-hint');
    });
  });

  describe('opening', () => {
    it('names the mailbox in the title and explains what happens', async () => {
      await open();

      expect(textOf(host.querySelector('.modal-title'))).toBe('Change the password of "Privat"');
      expect(textOf(host)).toContain('Distill stores it encrypted and then checks the connection right away');
    });

    it('shows the name of the mailbox as plain text, even when it looks like markup', async () => {
      await open('<img src=x onerror=alert(1)> <b>Privat</b>');

      expect(textOf(host.querySelector('.modal-title'))).toBe('Change the password of "<img src=x onerror=alert(1)> <b>Privat</b>"');
      expect(host.querySelector('.modal-title img, .modal-title b')).toBeNull();
    });

    it('has an empty password field with new-password, the opt-out attributes and the user name of the mailbox as its hidden identity', async () => {
      await open();

      expect(passwordField().value).toBe('');
      expect(passwordField().type).toBe('password');
      expect(passwordField().getAttribute('autocomplete')).toBe('new-password');
      expect(passwordField().getAttribute('name')).toBe('mailbox-password');
      expect(passwordField().getAttribute('maxlength')).toBe('800');
      expect(fixture.componentInstance.password()).toBe('');
      expectPasswordManagerOptOut(host, true);
      expectUsernameHint(host, 'ich@example.org');
    });

    it('never gives the hidden identity the name of the Distill owner, even for a mailbox user name that is "owner"', async () => {
      await open('Privat', 'Owner');

      expectUsernameHint(host, 'mailbox:Owner');
    });

    it('does not put the hidden identity into the request', async () => {
      await open();
      await typeSecret();

      await submit();

      const request = put();
      expect(request.request.body).toEqual({ password: SECRET_KEY });
      expect(JSON.stringify(request.request.body)).not.toContain('ich@example.org');
      request.flush(null, NO_CONTENT);
      test().flush({ ok: true, kind: 'Connected', messageCount: 1 });
      answerList();
    });

    it('has a status region and an alert region from the start, so a change in them is announced', async () => {
      await open();

      expect(host.querySelector('[role="status"][aria-live="polite"]')).not.toBeNull();
      expect(host.querySelector('[role="alert"][aria-live="assertive"]')).not.toBeNull();
    });
  });

  describe('checks before sending', () => {
    it('sends nothing for an empty password and says what is missing', async () => {
      await open();

      await submit();

      http.expectNone(PUT);
      expect(alertText()).toBe('Enter the mailbox password.');
    });

    it('sends nothing for a password that is only spaces, and empties the field', async () => {
      await open();
      typeInto(passwordField(), '   ');
      await settle(fixture);

      await submit();

      http.expectNone(PUT);
      expect(alertText()).toBe('Enter the mailbox password.');
      expect(passwordField().value).toBe('');
      expect(fixture.componentInstance.password()).toBe('');
    });

    it('sends a password with spaces at its ends exactly as typed', async () => {
      await open();
      typeInto(passwordField(), ' a b ');
      await settle(fixture);

      await submit();

      expect(put().request.body).toEqual({ password: ' a b ' });
    });
  });

  describe('saving', () => {
    it('empties the field and the model before the request is answered, and says that it is working', async () => {
      await open();
      await typeSecret();
      expect(fixture.componentInstance.password()).toBe(SECRET_KEY);

      await submit();

      expect(fixture.componentInstance.password()).toBe('');
      expect(passwordField().value).toBe('');
      expect(statusText()).toBe('Saving and checking … this can take up to 20 seconds.');
      expect(submitButton().disabled).toBe(true);
      expect(cancelButton().disabled).toBe(true);
      const request = put();
      expect(request.request.body).toEqual({ password: SECRET_KEY });
      request.flush(null, NO_CONTENT);
      test().flush({ ok: true, kind: 'Connected', messageCount: 3 });
      answerList();
    });

    it('sends only one request when the button is pressed twice', async () => {
      await open();
      await typeSecret();

      await submit();
      await submit();

      const requests = http.match({ method: 'PUT', url: PUT });
      expect(requests.length).toBe(1);
      requests[0].flush(null, NO_CONTENT);
      test().flush({ ok: true, kind: 'Connected', messageCount: 3 });
      answerList();
    });

    it('stores, tests, shows a toast naming the mailbox and closes when the connection works', async () => {
      await open();
      await typeSecret();

      await submit();
      put().flush(null, NO_CONTENT);
      http.expectNone(LIST);
      test().flush({ ok: true, kind: 'Connected', messageCount: 3 });
      answerList();
      await settle(fixture);

      expect(toastTexts()).toEqual(['The new password for "Privat" is stored and the connection works.']);
      expect(activeModal.close).toHaveBeenCalledTimes(1);
      expect(passwordField().value).toBe('');
      expect(fixture.componentInstance.password()).toBe('');
      expect(textOf(host)).not.toContain(SECRET_KEY);
    });

    it('says that the password is stored although the test failed, names the failure, and stays open and empty', async () => {
      await open();
      await typeSecret();

      await submit();
      put().flush(null, NO_CONTENT);
      test().flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      answerList();
      await settle(fixture);

      expect(alertText()).toContain('The new password is stored, but the connection check did not work:');
      expect(alertText()).toContain('The mail server rejected the password');
      expect(passwordField().value).toBe('');
      expect(passwordField().disabled).toBe(false);
      expect(submitButton().disabled).toBe(false);
      expect(cancelButton().disabled).toBe(false);
      expect(fixture.componentInstance.password()).toBe('');
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(toastTexts()).toEqual([]);
      expect(textOf(host)).not.toContain(SECRET_KEY);
    });

    it('offers "Close" instead of "Cancel" once the password is stored, because nothing is left to cancel', async () => {
      await open();
      expect(textOf(cancelButton())).toBe('Cancel');
      await typeSecret();

      await submit();
      put().flush(null, NO_CONTENT);
      test().flush({ ok: false, kind: 'ServerUnreachable', messageCount: null });
      answerList();
      await settle(fixture);

      expect(textOf(cancelButton())).toBe('Close');
    });

    it('drops the general app-password sentence after a rejected password at a provider with its own hint', async () => {
      await open('Privat', 'name@hostpoint.ch', 'imap.mail.hostpoint.ch');
      await typeSecret();

      await submit();
      put().flush(null, NO_CONTENT);
      test().flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      answerList();
      await settle(fixture);

      expect(alertText()).toBe('The new password is stored, but the connection check did not work: The mail server rejected the password.');
      expect(textOf(host.querySelector('#mailbox-password-provider-hint'))).toContain('Hostpoint Control Panel');
    });

    it('keeps the general app-password sentence after a rejected password at a server without a hint', async () => {
      await open();
      await typeSecret();

      await submit();
      put().flush(null, NO_CONTENT);
      test().flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      answerList();
      await settle(fixture);

      expect(alertText()).toContain('Many providers require a separate app password');
    });

    it('lets the owner try again after a failed check, with the field empty', async () => {
      await open();
      await typeSecret();
      await submit();
      put().flush(null, NO_CONTENT);
      test().flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      answerList();
      await settle(fixture);

      typeInto(passwordField(), 'second-try');
      await settle(fixture);
      await submit();

      const second = put();
      expect(second.request.body).toEqual({ password: 'second-try' });
      expect(alertText()).toBe('');
      second.flush(null, NO_CONTENT);
      test().flush({ ok: true, kind: 'Connected', messageCount: 1 });
      answerList();
    });

    it('says that the check did not work when only the test request fails, and that the password is stored', async () => {
      await open();
      await typeSecret();

      await submit();
      put().flush(null, NO_CONTENT);
      test().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(alertText()).toContain('The new password is stored');
      expect(alertText()).toContain('Distill does not answer');
    });

    it('empties the field and names the reason when the API refuses the password (400)', async () => {
      await open();
      await typeSecret();

      await submit();
      put().flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toContain('Distill cannot store this password');
      expect(passwordField().value).toBe('');
      expect(fixture.componentInstance.password()).toBe('');
      expect(textOf(host)).not.toContain(SECRET_KEY);
      expect(activeModal.close).not.toHaveBeenCalled();
      http.expectNone(TEST);
    });

    it('does not test a Microsoft mailbox (409) and says it has to be signed in again', async () => {
      await open();
      await typeSecret();

      await submit();
      put().flush(null, { status: 409, statusText: 'Conflict' });
      answerList();
      await settle(fixture);

      expect(alertText()).toContain('signs in through Microsoft');
      expect(passwordField().value).toBe('');
      http.expectNone(TEST);
    });

    it('says that Distill does not answer when the API is unreachable, and the field stays empty', async () => {
      await open();
      await typeSecret();

      await submit();
      put().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(alertText()).toContain('Distill does not answer');
      expect(passwordField().value).toBe('');
      expect(fixture.componentInstance.password()).toBe('');
    });

    it('closes by itself when the mailbox is gone, because the page says so', async () => {
      await open();
      await typeSecret();

      await submit();
      put().flush(null, { status: 404, statusText: 'Not Found' });
      answerList();
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      expect(page.actionErrorKey()).toBe('mailboxes.error.gone');
    });

    it('is no longer busy when it closes after a working connection, so that the page can close it', async () => {
      await open();
      await typeSecret();

      await submit();
      put().flush(null, NO_CONTENT);
      test().flush({ ok: true, kind: 'Connected', messageCount: 3 });
      answerList();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
    });

    it('closes when the session ended during the save (401), because the sign-in page takes over', async () => {
      await open();
      await typeSecret();

      await submit();
      put().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      expect(alertText()).toBe('');
    });

    it('closes when the session ended during the check that follows the save (401)', async () => {
      await open();
      await typeSecret();

      await submit();
      put().flush(null, NO_CONTENT);
      test().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
    });
  });

  describe('leaving', () => {
    it('empties the field and the model on cancel and dismisses the dialog without a request', async () => {
      await open();
      await typeSecret();

      cancelButton().click();
      await settle(fixture);

      expect(fixture.componentInstance.password()).toBe('');
      expect(passwordField().value).toBe('');
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectNone(PUT);
    });

    it('empties the model when the dialog is destroyed, which is what Esc and a click on the backdrop do', async () => {
      await open();
      await typeSecret();
      expect(fixture.componentInstance.password()).toBe(SECRET_KEY);

      fixture.destroy();

      expect(fixture.componentInstance.password()).toBe('');
    });
  });
});
