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
import { MailboxConnectionDialogComponent } from './mailbox-connection-dialog.component';
import { MailboxConnectionTarget } from './mailbox-connection-target.interface';

const CONNECTION = '/api/source-accounts/a-1/connection';
const LIST = '/api/source-accounts';
const TARGET: MailboxConnectionTarget = {
  accountId: 'a-1',
  displayName: 'Privat',
  host: 'imap.example.org',
  port: 993,
  useSsl: true,
  userName: 'ich@example.org',
};

describe('MailboxConnectionDialogComponent', () => {
  let fixture: ComponentFixture<MailboxConnectionDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let page: MailboxesPageService;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let busyWhenLeaving: boolean | null;

  const open = async (target: MailboxConnectionTarget = TARGET): Promise<void> => {
    busyWhenLeaving = null;
    const leave = (): void => {
      busyWhenLeaving = fixture.componentInstance.busy();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [MailboxConnectionDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    page = TestBed.inject(MailboxesPageService);
    fixture = TestBed.createComponent(MailboxConnectionDialogComponent);
    fixture.componentInstance.configure(target);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const passwordField = (): HTMLInputElement => el<HTMLInputElement>('#mailbox-connection-password');
  const submitButton = (): HTMLButtonElement => el<HTMLButtonElement>('#mailbox-connection-submit');
  const cancelButton = (): HTMLButtonElement => el<HTMLButtonElement>('#mailbox-connection-cancel');
  const alertText = (): string => textOf(el('#mailbox-connection-error'));
  const statusText = (): string => textOf(el('#mailbox-connection-status'));
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);
  const type = async (selector: string, value: string): Promise<void> => {
    typeInto(el<HTMLInputElement>(selector), value);
    await settle(fixture);
  };
  const submit = async (): Promise<void> => {
    submitButton().click();
    await settle(fixture);
  };
  const put = (): TestRequest => http.expectOne({ method: 'PUT', url: CONNECTION });
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };

  afterEach(() => http.verify({ ignoreCancelled: true }));

  describe('opening', () => {
    it('names the mailbox, says that the settings are tested before they are stored, and is prefilled with the stored settings', async () => {
      await open({ ...TARGET, port: 143, useSsl: false });

      expect(textOf(el('.modal-title'))).toBe('Edit the connection of "Privat"');
      expect(textOf(el('.intro'))).toContain('stores them only when the connection works');
      expect(el<HTMLInputElement>('#mailbox-connection-host').value).toBe('imap.example.org');
      expect(el<HTMLInputElement>('#mailbox-connection-port').value).toBe('143');
      expect(el<HTMLInputElement>('#mailbox-connection-encryption-starttls').checked).toBe(true);
      expect(el<HTMLInputElement>('#mailbox-connection-user').value).toBe('ich@example.org');
      expect(textOf(submitButton())).toBe('Check and save');
    });

    it('has an empty optional password field with the opt-out attributes, the mailbox user as hidden identity and the keep hint', async () => {
      await open();

      expect(passwordField().value).toBe('');
      expect(passwordField().type).toBe('password');
      expect(passwordField().getAttribute('autocomplete')).toBe('new-password');
      expect(passwordField().required).toBe(false);
      expectPasswordManagerOptOut(host, true);
      expectUsernameHint(host, 'ich@example.org');
      expect(textOf(el('#mailbox-connection-password-hint'))).toContain('The stored password stays as long as you type nothing here.');
      expect(textOf(el('#mailbox-connection-password-hint'))).toContain('never sends the stored password to another server');
      expect(passwordField().getAttribute('aria-describedby')).toContain('mailbox-connection-password-hint');
    });

    it('has a status region and an alert region from the start', async () => {
      await open();

      expect(el('#mailbox-connection-status').getAttribute('aria-live')).toBe('polite');
      expect(el('#mailbox-connection-error').getAttribute('role')).toBe('alert');
    });

    it('shows the hint of the provider next to the password field as soon as the server has one', async () => {
      await open();
      expect(el('#mailbox-connection-provider-hint')).toBeNull();

      await type('#mailbox-connection-host', 'imap.gmail.com');

      expect(textOf(el('#mailbox-connection-provider-hint'))).toContain('Google app password');
      expect(passwordField().getAttribute('aria-describedby')).toContain('mailbox-connection-provider-hint');
    });
  });

  describe('checks before sending', () => {
    it.each([
      ['#mailbox-connection-host', ''],
      ['#mailbox-connection-host', 'https://imap.example.org'],
      ['#mailbox-connection-port', '70000'],
    ])('sends nothing when %s is "%s"', async (selector, value) => {
      await open();
      await type(selector, value);

      await submit();

      http.expectNone(CONNECTION);
      expect(alertText()).not.toBe('');
    });

    it('refuses a Microsoft mail server without sending anything', async () => {
      await open();
      await type('#mailbox-connection-host', 'outlook.office365.com');
      typeInto(passwordField(), SECRET_KEY);
      await settle(fixture);

      await submit();

      http.expectNone(CONNECTION);
      expect(alertText()).toContain('never asks for a Microsoft password');
      expect(passwordField().value).toBe('');
    });

    it('moves the port with the encryption as long as the reader did not type one', async () => {
      await open();

      el<HTMLInputElement>('#mailbox-connection-encryption-starttls').click();
      await settle(fixture);

      expect(el<HTMLInputElement>('#mailbox-connection-port').value).toBe('143');
    });
  });

  describe('saving', () => {
    it('sends the settings trimmed and no password when the field is empty and the server stays, which keeps the stored one', async () => {
      await open();
      await type('#mailbox-connection-host', ' IMAP.example.org ');
      await type('#mailbox-connection-user', ' neu@example.org ');

      await submit();

      expect(put().request.body).toEqual({ host: 'IMAP.example.org', port: 993, useSsl: true, userName: 'neu@example.org', password: null });
    });

    it('asks for the password again when the server changed, and sends nothing until it is typed', async () => {
      await open();
      await type('#mailbox-connection-host', 'imap.neu.example.org');

      await submit();

      http.expectNone(CONNECTION);
      expect(alertText()).toContain('Type the password again');

      typeInto(passwordField(), SECRET_KEY);
      await settle(fixture);
      await submit();

      expect(put().request.body).toEqual({ host: 'imap.neu.example.org', port: 993, useSsl: true, userName: 'ich@example.org', password: SECRET_KEY });
    });

    it('sends a typed password exactly as typed, and empties the field and the model before the answer', async () => {
      await open();
      typeInto(passwordField(), ` ${SECRET_KEY} `);
      await settle(fixture);

      await submit();

      expect(fixture.componentInstance.password()).toBe('');
      expect(passwordField().value).toBe('');
      expect(statusText()).toContain('Checking');
      expect(submitButton().disabled).toBe(true);
      expect(cancelButton().disabled).toBe(true);
      expect(fixture.componentInstance.busy()).toBe(true);
      const request = put();
      expect(request.request.body.password).toBe(` ${SECRET_KEY} `);
      request.flush({ saved: false, test: { ok: false, kind: 'ServerUnreachable', messageCount: null } });
    });

    it('sends only one request when it is pressed twice', async () => {
      await open();
      await submit();
      await submit();

      expect(http.match({ method: 'PUT', url: CONNECTION }).length).toBe(1);
    });

    it('shows a toast and closes when the settings are stored; the row gets the new result', async () => {
      await open();
      await submit();
      put().flush({ saved: true, test: { ok: true, kind: 'Connected', messageCount: 3 } });
      answerList();
      await settle(fixture);

      expect(toastTexts()).toEqual(['The connection of "Privat" is saved and works.']);
      expect(activeModal.close).toHaveBeenCalledWith(true);
      expect(busyWhenLeaving).toBe(false);
      expect(page.results()['a-1'].ok).toBe(true);
    });

    it('stays open when the test fails, says that nothing was changed and why', async () => {
      await open();
      await submit();
      put().flush({ saved: false, test: { ok: false, kind: 'ServerUnreachable', messageCount: null } });
      await settle(fixture);

      expect(alertText()).toContain('Nothing was changed');
      expect(alertText()).toContain('cannot be reached');
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(activeModal.dismiss).not.toHaveBeenCalled();
      expect(textOf(cancelButton())).toBe('Close');
      expect(toastTexts()).toEqual([]);
      expect(page.results()['a-1']).toBeUndefined();
    });

    it('shows the hint of the provider of the tested server after a rejected password', async () => {
      await open();
      await type('#mailbox-connection-host', 'imap.mail.yahoo.com');
      typeInto(passwordField(), SECRET_KEY);
      await settle(fixture);
      await submit();
      put().flush({ saved: false, test: { ok: false, kind: 'AuthenticationFailed', messageCount: null } });
      await settle(fixture);

      expect(alertText()).toContain('Nothing was changed');
      expect(textOf(el('#mailbox-connection-rejected-hint'))).toContain('Yahoo app password');
      expect(el('#mailbox-connection-provider-hint')).toBeNull();
    });

    it('shows no provider hint after a rejected password for a server without one', async () => {
      await open();
      await submit();
      put().flush({ saved: false, test: { ok: false, kind: 'AuthenticationFailed', messageCount: null } });
      await settle(fixture);

      expect(el('#mailbox-connection-rejected-hint')).toBeNull();
    });

    it.each([
      [400, 'Distill does not accept these settings'],
      [409, 'not a mailbox with a password'],
      [422, 'Another mailbox in Distill already reads this mailbox'],
    ])('names a refusal (%s) and stays open', async (status, text) => {
      await open();
      await submit();
      put().flush(null, { status, statusText: 'Refused' });
      answerList();
      await settle(fixture);

      expect(alertText()).toContain(text);
      expect(activeModal.dismiss).not.toHaveBeenCalled();
    });

    it('closes by itself when the mailbox is gone (404) or the session ended (401)', async () => {
      await open();
      await submit();
      put().flush(null, { status: 404, statusText: 'Not Found' });
      answerList();
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalled();
      expect(busyWhenLeaving).toBe(false);
    });

    it('closes by itself when the session ended (401)', async () => {
      await open();
      await submit();
      put().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalled();
    });

    it('never shows the password in the dialog, a toast or the page', async () => {
      await open();
      typeInto(passwordField(), SECRET_KEY);
      await settle(fixture);
      await submit();
      put().flush({ saved: false, test: { ok: false, kind: 'AuthenticationFailed', messageCount: null } });
      await settle(fixture);

      expect(textOf(host)).not.toContain(SECRET_KEY);
      expect(JSON.stringify(toastTexts())).not.toContain(SECRET_KEY);
      expect(JSON.stringify(page.results())).not.toContain(SECRET_KEY);
    });
  });

  describe('leaving', () => {
    it('empties the password and closes on cancel without a request', async () => {
      await open();
      typeInto(passwordField(), SECRET_KEY);
      await settle(fixture);

      cancelButton().click();

      expect(fixture.componentInstance.password()).toBe('');
      expect(activeModal.dismiss).toHaveBeenCalled();
      http.expectNone(CONNECTION);
    });

    it('empties the password when the dialog is destroyed', async () => {
      await open();
      typeInto(passwordField(), SECRET_KEY);
      await settle(fixture);
      const dialog = fixture.componentInstance;

      fixture.destroy();

      expect(dialog.password()).toBe('');
    });
  });
});
