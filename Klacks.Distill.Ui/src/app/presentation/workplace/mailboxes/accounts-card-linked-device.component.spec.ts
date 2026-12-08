// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NEVER } from 'rxjs';
import { REQUEST_TIME_LIMIT } from '../../../application/polling/request-time-limit.token';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { MailboxesPageService } from '../../../application/mailboxes/mailboxes-page.service';
import { LinkedDeviceSession } from '../../../domain/models/linked-devices/linked-device-session.interface';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { answerLinkedDeviceReads, helperOf } from '../../../testing/linked-devices.testing';
import { inModal, modalAccessibleName, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { AccountsCardComponent } from './accounts-card.component';

const LIST = '/api/source-accounts';
const HELPERS = '/api/linked-device-helpers';
const SESSIONS = '/api/linked-device-sessions';
const ACCOUNT = '/api/source-accounts/w-1';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

const whatsApp = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'w-1',
  displayName: 'Privat',
  host: '',
  userName: 'Anna',
  folder: '',
  isEnabled: true,
  lastSyncUtc: '2026-12-03T09:00:00Z',
  lastError: null,
  authKind: 'LinkedDevice',
  needsSignIn: false,
  kind: 'WhatsApp',
  processingMode: 'NotifyOnly',
  aiAllowed: false,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  ...overrides,
});

const session = (overrides: Partial<LinkedDeviceSession> = {}): LinkedDeviceSession => ({
  accountId: 'w-1',
  network: 'WhatsApp',
  running: true,
  connected: true,
  lastServerTrafficUtc: '2026-12-03T09:59:00Z',
  notified: 7,
  state: 'Connected',
  bannedUntilUtc: null,
  restartsStopped: false,
  helperVersion: '1.0.0',
  helperBuiltUtc: '2026-11-30T10:00:00Z',
  ...overrides,
});

describe('AccountsCardComponent: WhatsApp and Signal accounts', () => {
  let fixture: ComponentFixture<AccountsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (accounts: readonly SourceAccountSummary[], sessions: readonly LinkedDeviceSession[] = [session()]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [AccountsCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        noAnimationProvider,
        { provide: REQUEST_TIME_LIMIT, useValue: () => NEVER },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AccountsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: LIST }).flush(accounts);
    await settle(fixture);
    http.match({ method: 'GET', url: SESSIONS }).forEach((request) => request.flush(sessions));
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.mailbox-row'));
  const button = (row: HTMLElement, cssClass: string): HTMLButtonElement | null => row.querySelector(`button.${cssClass}`);
  const actions = (row: HTMLElement): string[] =>
    Array.from(row.querySelectorAll<HTMLButtonElement>('.actions button')).map((element) => Array.from(element.classList).find((name) => name.endsWith('-button')) ?? '');
  const answerList = (accounts: readonly SourceAccountSummary[]): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush(accounts));
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      answerLinkedDeviceReads(http);
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  describe('a row', () => {
    it('says the account only notifies without AI, fixed, and shows what the supervisor knows', async () => {
      await open([whatsApp()]);

      const row = rows()[0];
      expect(textOf(row.querySelector('small.mode'))).toBe('Mode: only notify, without AI (fixed)');
      expect(textOf(row.querySelector('app-linked-device-session'))).toBe('connected Notified since Distill started: 7');
    });

    it('offers the test, the preview, the appearance and delete, and no AI choice', async () => {
      await open([whatsApp()]);

      expect(actions(rows()[0])).toEqual(['test-button', 'mode-button', 'appearance-button', 'delete-button']);
      expect(button(rows()[0], 'mode-button')?.getAttribute('aria-label') ?? '').toContain('Set the preview of "Privat"');
    });

    it('offers "link again" when the device was removed on the phone, and opens the link dialog for it', async () => {
      await open([whatsApp({ needsSignIn: true, lastError: 'SignInRequired' })]);

      const relink = button(rows()[0], 'relink-button') as HTMLButtonElement;
      expect(relink).not.toBeNull();
      relink.click();
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Link "Privat" again');
      inModal<HTMLButtonElement>('#linked-device-cancel').click();
      await renderAll(fixture);
      answerList([whatsApp({ needsSignIn: true, lastError: 'SignInRequired' })]);
    });

    it('offers "try again" for a helper whose restarts were stopped, and reads the sessions again', async () => {
      await open([whatsApp()], [session({ restartsStopped: true, running: false, state: null })]);

      expect(textOf(rows()[0].querySelector('app-linked-device-session'))).toContain('Distill has stopped restarting the helper program for now.');
      button(rows()[0], 'restart-helper-button')?.click();
      await settle(fixture);

      http.expectOne({ method: 'POST', url: '/api/linked-device-sessions/w-1/restart' }).flush(null, NO_CONTENT);
      http.expectOne({ method: 'GET', url: SESSIONS }).flush([session()]);
      await settle(fixture);
      expect(button(rows()[0], 'restart-helper-button')).toBeNull();
    });

    it('offers only the preview in the mode dialog, never AI, even when the API reports AI as allowed', async () => {
      await open([whatsApp({ aiAllowed: true, processingMode: 'Distill' })]);

      button(rows()[0], 'mode-button')?.click();
      await renderAll(fixture);

      expect(document.querySelector('#processing-mode-distill')).toBeNull();
      expect(document.querySelector('#processing-mode-notify-only')).toBeNull();
      expect(document.querySelector('app-bot-messages-switch')).toBeNull();
      expect(document.querySelector('#processing-mode-telegram-warning')).toBeNull();
      const body = textOf(inModal('.modal-body'));
      expect(body).toContain('This account always only notifies, without AI; this cannot be changed.');
      expect(body).toContain('No AI sees it.');
      expect(body).not.toContain('Summarise with AI');
      inModal<HTMLButtonElement>('#processing-mode-submit').click();
      await renderAll(fixture);

      const saved = http.expectOne({ method: 'PUT', url: `${ACCOUNT}/processing-mode` });
      expect(saved.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: true });
      saved.flush(null, NO_CONTENT);
      await renderAll(fixture);
      answerList([whatsApp()]);
    });

    it('says how long the connection test can take', async () => {
      await open([whatsApp()]);

      button(rows()[0], 'test-button')?.click();
      await settle(fixture);

      expect(textOf(rows()[0])).toContain('this can take up to two and a half minutes');
      http.expectOne({ method: 'POST', url: `${ACCOUNT}/test` }).flush({ ok: false, kind: 'DeviceKeysInUse', messageCount: null });
      answerList([whatsApp()]);
      await settle(fixture);
      expect(textOf(rows()[0])).toContain('Another program signed in with the keys of this Distill device.');
      http.expectOne({ method: 'GET', url: SESSIONS }).flush([session({ state: 'KeysInUse' })]);
      await settle(fixture);
      expect(textOf(rows()[0].querySelector('app-linked-device-session'))).toContain('keys used by another program');
    });

    it('reads the sessions only when the set of WhatsApp and Signal accounts changes, not on every reload of the list', async () => {
      await open([whatsApp()]);

      fixture.debugElement.injector.get(MailboxesPageService).load();
      http.expectOne({ method: 'GET', url: LIST }).flush([whatsApp({ displayName: 'Neu' })]);
      await settle(fixture);
      http.expectNone(SESSIONS);

      fixture.debugElement.injector.get(MailboxesPageService).load();
      http.expectOne({ method: 'GET', url: LIST }).flush([whatsApp(), whatsApp({ id: 's-1', kind: 'Signal' })]);
      await settle(fixture);
      http.expectOne({ method: 'GET', url: SESSIONS }).flush([]);
    });

    it.each([
      ['SignInRequired', 'The link was ended on the phone or has expired.'],
      ['HelperMissing', 'The helper program is missing in this installation; it comes with the next Distill update.'],
      ['PrimaryDeviceIdle', 'Open the app on your phone, otherwise the network ends the link.'],
      ['NetworkTemporaryBan', 'The network has temporarily banned your account.'],
    ])('explains the last error %s in plain words', async (lastError, text) => {
      await open([whatsApp({ lastError })]);

      expect(textOf(rows()[0])).toContain(text);
    });
  });

  describe('adding', () => {
    it('opens the link dialog for WhatsApp from the add choice, and after Done says so and reads the list and the sessions again', async () => {
      await open([]);
      http.expectNone(HELPERS);

      (host.querySelector('button.add-mailbox') as HTMLButtonElement).click();
      await renderAll(fixture);
      http.expectOne({ method: 'GET', url: HELPERS }).flush([helperOf('WhatsApp'), helperOf('Signal', { available: false, reason: 'FileMissing' })]);
      await renderAll(fixture);
      expect(inModal<HTMLButtonElement>('#account-kind-signal').disabled).toBe(true);
      inModal<HTMLButtonElement>('#account-kind-whatsapp').click();
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Connect WhatsApp');
      inModal<HTMLInputElement>('#linked-device-understood').click();
      inModal<HTMLInputElement>('#linked-device-not-business').click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#linked-device-submit').click();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/linked-device-links' }).flush({ linkId: 'l-1', expiresUtc: '2026-12-03T10:03:00Z' });
      await renderAll(fixture);
      http
        .expectOne({ method: 'GET', url: '/api/linked-device-links/l-1' })
        .flush({ phase: 'Done', display: null, data: null, expiresUtc: null, accountId: 'w-1', renewed: false, reason: null });
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#linked-device-finish').click();
      await renderAll(fixture);

      expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toContain('"WhatsApp" is linked.');
      answerList([whatsApp()]);
      await settle(fixture);
      http.match({ method: 'GET', url: SESSIONS }).filter((request) => !request.cancelled).forEach((request) => request.flush([session()]));
      await settle(fixture);
      expect(rows()).toHaveLength(1);
    });
  });

  describe('deleting', () => {
    const removeFirst = async (logout: string | null): Promise<void> => {
      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);
      expect(modalAccessibleName()).toBe('Remove the account from Distill?');
      expect(textOf(inModal('.modal-body'))).toContain('Distill also logs its device "Klacks Distill (read-only)" out at the network');
      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await renderAll(fixture);
      expect(textOf(rows()[0])).toContain('this can take up to a minute');
      http.expectOne({ method: 'DELETE', url: ACCOUNT }).flush(null, logout === null ? NO_CONTENT : { ...NO_CONTENT, headers: { 'X-Distill-Remote-Logout': logout } });
      answerList([]);
      await renderAll(fixture);
    };

    it('says nothing more when the device was logged out', async () => {
      await open([whatsApp()]);
      await removeFirst('done');

      expect(textOf(host.querySelector('.page-notice'))).toBe('');
    });

    it.each(['failed', null])('tells the owner to remove the device under Linked devices when the log-out was not confirmed (%s)', async (logout) => {
      await open([whatsApp()]);
      await removeFirst(logout);

      expect(textOf(host.querySelector('.page-notice'))).toBe(
        'Distill removed the account but could not confirm that its device is logged out. Please remove the device "Klacks Distill (read-only)" yourself under "Linked devices" on your phone.',
      );
    });
  });

  describe('the Signal helper of a linked Signal account', () => {
    const signal = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
      whatsApp({ id: 's-1', kind: 'Signal', displayName: 'Signal privat', ...overrides });

    it('offers to install a missing helper at the account, points its state there, and reads helpers and sessions again after it', async () => {
      await open([signal({ lastError: 'HelperMissing' })], [session({ accountId: 's-1', network: 'Signal' })]);
      http.expectOne({ method: 'GET', url: HELPERS }).flush([helperOf('WhatsApp'), helperOf('Signal', { available: false, reason: 'FileMissing', installable: true })]);
      await settle(fixture);

      const row = rows()[0];
      expect(textOf(row.querySelector('.state'))).toContain('Install it with the command at this account');
      const install = row.querySelector('#account-s-1-signal-install') as HTMLButtonElement;
      expect(install.getAttribute('aria-label')).toBe('Install helper program');

      install.click();
      http.expectOne({ method: 'POST', url: '/api/linked-device-helpers/signal/install' }).flush({ outcome: 'Installed' });
      await settle(fixture);

      http.expectOne({ method: 'GET', url: HELPERS }).flush([helperOf('WhatsApp'), helperOf('Signal')]);
      http.expectOne({ method: 'GET', url: SESSIONS }).flush([session({ accountId: 's-1', network: 'Signal' })]);
      await settle(fixture);
      expect(host.querySelector('#account-s-1-signal-install')).toBeNull();
      expect(textOf(host.querySelector('#account-s-1-signal-install-result'))).toBe('The helper program is installed and checked. Signal is ready now.');
    });

    it('offers the new version at a working account and keeps the usual texts otherwise', async () => {
      await open([signal()], [session({ accountId: 's-1', network: 'Signal' })]);
      http.expectOne({ method: 'GET', url: HELPERS }).flush([helperOf('WhatsApp'), helperOf('Signal', { updateAvailable: true })]);
      await settle(fixture);

      expect((host.querySelector('#account-s-1-signal-install') as HTMLButtonElement).getAttribute('aria-label')).toBe('Install new version');
    });

    it('keeps the text "comes with the next update" where Distill cannot install the helper itself', async () => {
      await open([signal({ lastError: 'HelperMissing' })], [session({ accountId: 's-1', network: 'Signal' })]);
      http.expectOne({ method: 'GET', url: HELPERS }).flush([helperOf('WhatsApp'), helperOf('Signal', { available: false, reason: 'NotConfigured' })]);
      await settle(fixture);

      expect(host.querySelector('#account-s-1-signal-install')).toBeNull();
      expect(textOf(rows()[0].querySelector('.state'))).toContain('next Distill update');
    });
  });

  describe('the helper list', () => {
    it('is not part of the card for WhatsApp: its helper comes with Distill and is read and shown only when adding an account', async () => {
      await open([]);
      http.expectNone(HELPERS);

      expect(host.querySelector('app-linked-device-helpers')).toBeNull();
      expect(host.querySelector('[data-network]')).toBeNull();
    });

    it('reads no sessions when there is no WhatsApp or Signal account', async () => {
      await open([]);

      http.expectNone(SESSIONS);
    });
  });
});
