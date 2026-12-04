// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { inModal, modalAccessibleName, modalIsOpen, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AccountsCardComponent } from './accounts-card.component';

const LIST = '/api/source-accounts';
const ACCOUNT = '/api/source-accounts/t-1';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

const telegram = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 't-1',
  displayName: 'Mein Telegram',
  host: '',
  userName: 'Anna (…42)',
  folder: '',
  isEnabled: true,
  lastSyncUtc: '2026-11-28T09:00:00Z',
  lastError: null,
  authKind: 'TelegramSession',
  needsSignIn: false,
  kind: 'Telegram',
  processingMode: 'NotifyOnly',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  iconKey: null,
  ...overrides,
});

describe('AccountsCardComponent: Telegram accounts', () => {
  let fixture: ComponentFixture<AccountsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (accounts: readonly SourceAccountSummary[]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [AccountsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), noAnimationProvider],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AccountsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: LIST }).flush(accounts);
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.mailbox-row'));
  const cells = (row: HTMLElement): HTMLElement[] =>
    ['.name', '.address', '.sign-in', '.last-sync', '.state-cell'].map((selector) => row.querySelector(selector) as HTMLElement);
  const button = (row: HTMLElement, cssClass: string): HTMLButtonElement | null => row.querySelector(`button.${cssClass}`);
  const actions = (row: HTMLElement): string[] =>
    Array.from(row.querySelectorAll<HTMLButtonElement>('.actions button')).map(
      (element) => Array.from(element.classList).find((name) => name.endsWith('-button')) ?? '',
    );
  const answerList = (accounts: readonly SourceAccountSummary[]): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush(accounts));
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      answerList([]);
      http.match(() => true).filter((request) => !request.cancelled).forEach((request) => request.flush(null, NO_CONTENT));
      answerLinkedDeviceReads(http);
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  describe('the page intro', () => {
    it('says that Distill asks Telegram to end its sign-in also when a sign-in is renewed or fails, not only on removal', async () => {
      await open([telegram()]);

      const intro = textOf(host.querySelector('#mailboxes-intro'));
      expect(intro).toContain('asks Telegram to end a sign-in of its own when you remove the account, when you sign in again (it then ends the replaced one) and when a sign-in fails that Telegram may already have accepted');
      expect(intro).toContain('Telegram messages go to an AI only if you switch that on yourself for a Telegram account (with the mode icon, after a warning); until then a Telegram account runs without AI.');
      expect(intro).not.toContain('For now');
    });
  });

  describe('a Telegram row', () => {
    it('shows the name, the shortened user name, "Telegram" and that it runs without AI', async () => {
      await open([telegram()]);

      const row = cells(rows()[0]);
      expect(textOf(row[0])).toBe('Mein Telegram');
      expect(textOf(row[1])).toBe('Anna (…42)');
      expect(textOf(row[2]).startsWith('Telegram ')).toBe(true);
      expect(textOf(row[2].querySelector('small.mode'))).toBe('Mode: only notify, without AI');
      expect(row[2].querySelector('.workspace')).toBeNull();
      expect(textOf(row[4])).toBe('OK');
    });

    it('shows "summarise with AI" for an account the user switched AI on for', async () => {
      await open([telegram({ processingMode: 'Distill' })]);

      expect(textOf(cells(rows()[0])[2].querySelector('small.mode'))).toBe('Mode: summarise with AI (switched on by you)');
    });

    it('shows "unknown" for a mode this UI does not know', async () => {
      await open([telegram({ processingMode: 'Summarise' as SourceAccountSummary['processingMode'] })]);

      expect(textOf(cells(rows()[0])[2].querySelector('small.mode'))).toBe('Mode: unknown');
    });

    it('offers the test, a new sign-in, the mode, the appearance and delete, never a password or key action', async () => {
      await open([telegram()]);

      expect(actions(rows()[0])).toEqual(['test-button', 'telegram-sign-in-button', 'mode-button', 'appearance-button', 'delete-button']);
      expect(button(rows()[0], 'telegram-sign-in-button')?.getAttribute('aria-label')).toBe('Sign "Mein Telegram" in to Telegram again');
    });

    it('highlights the new sign-in and says why when Telegram no longer accepts it', async () => {
      await open([telegram({ needsSignIn: true, lastError: 'SignInRequired' })]);

      expect(button(rows()[0], 'telegram-sign-in-button')?.classList.contains('tone-attention')).toBe(true);
      expect(textOf(cells(rows()[0])[4])).toContain('Telegram no longer accepts the sign-in of Distill');
    });

    it('says "without bots and apps" when that switch is off', async () => {
      await open([telegram({ includeBotMessages: false })]);

      expect(textOf(cells(rows()[0])[2].querySelector('small.bots-off'))).toBe('Without bots and apps');
    });

    it.each(['TelegramFloodWait', 'TelegramTimeLimit', 'TelegramListIncomplete'])(
      'shows %s as a warning without "without success" and without the attention mark',
      async (lastError) => {
        await open([telegram({ lastError })]);

        expect(textOf(cells(rows()[0])[3])).not.toContain('without success');
        expect(cells(rows()[0])[4].querySelector('.attention')).toBeNull();
        expect(textOf(cells(rows()[0])[4])).not.toContain(lastError);
      },
    );

    it('shows an error the UI has no sentence for as the general sentence with the detail', async () => {
      await open([telegram({ lastError: 'SourcePlatformMismatchException' })]);

      expect(cells(rows()[0])[4].querySelector('.attention')).not.toBeNull();
      expect(textOf(cells(rows()[0])[4].querySelector('.error-detail'))).toContain('SourcePlatformMismatchException');
    });
  });

  describe('the connection test', () => {
    it.each([
      [{ ok: true, kind: 'Connected', messageCount: null }, 'Connected. Telegram accepts the sign-in of Distill.'],
      [{ ok: false, kind: 'TelegramFloodWait', messageCount: null }, 'Telegram has asked Distill to wait. Try the check again later.'],
      [{ ok: false, kind: 'TelegramUnreachable', messageCount: null }, 'did not answer within 30 seconds'],
      [{ ok: false, kind: 'SignInRequired', messageCount: null }, 'Telegram no longer accepts the sign-in of Distill'],
      [{ ok: true, kind: 'AuthenticationFailed', messageCount: 3 }, 'The check at Telegram did not work'],
    ])('shows %j in Telegram words', async (result, text) => {
      await open([telegram()]);

      button(rows()[0], 'test-button')?.click();
      await settle(fixture);
      http.expectOne({ method: 'POST', url: `${ACCOUNT}/test` }).flush(result);
      answerList([telegram()]);
      await settle(fixture);

      expect(textOf(rows()[0].querySelector('.row-status'))).toContain(text);
    });
  });

  describe('adding and signing in again', () => {
    it('opens the Telegram dialog from the kind choice', async () => {
      await open([]);

      (host.querySelector('button.add-mailbox') as HTMLButtonElement).click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#account-kind-telegram').click();
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Connect Telegram');
      expect(textOf(inModal('#telegram-sign-in-step-heading'))).toBe('How it works');
    });

    it('opens the dialog at the phone number for a new sign-in of the account', async () => {
      await open([telegram()]);

      button(rows()[0], 'telegram-sign-in-button')?.click();
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Sign in to Telegram again: Mein Telegram');
      expect(inModal('#telegram-sign-in-phone')).not.toBeNull();
    });

    it('closes the dialog without a request when it is cancelled before the code was requested', async () => {
      await open([telegram()]);
      button(rows()[0], 'telegram-sign-in-button')?.click();
      await renderAll(fixture);

      inModal<HTMLButtonElement>('#telegram-sign-in-cancel').click();
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
      http.expectNone({ method: 'POST', url: '/api/telegram-sign-ins/accounts/t-1' });
      answerList([telegram()]);
    });
  });

  describe('deleting a Telegram account', () => {
    it('says that Distill ends its own sign-in at Telegram and that the chats stay, and deletes after the confirmation', async () => {
      await open([telegram()]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);

      const body = textOf(inModal('.modal-body'));
      expect(modalAccessibleName()).toBe('Remove the Telegram account from Distill?');
      expect(body).toContain('Distill also tries once to end its own sign-in at Telegram (the device "Klacks Distill (read-only)")');
      expect(body).not.toContain('asks Telegram once');
      expect(body).toContain('Nothing changes in your chats.');
      http.expectNone({ method: 'DELETE', url: ACCOUNT });

      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await renderAll(fixture);
      http.expectOne({ method: 'DELETE', url: ACCOUNT }).flush(null, { ...NO_CONTENT, headers: { 'X-Distill-Remote-Logout': 'done' } });
      answerList([]);
      await renderAll(fixture);

      expect(rows()).toHaveLength(0);
      expect(textOf(host.querySelector('.page-notice'))).toBe('');
    });

    it('tells the user to end the device under Devices himself when the log-out failed', async () => {
      await open([telegram()]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await renderAll(fixture);
      http.expectOne({ method: 'DELETE', url: ACCOUNT }).flush(null, { ...NO_CONTENT, headers: { 'X-Distill-Remote-Logout': 'failed' } });
      answerList([]);
      await renderAll(fixture);

      const notice = host.querySelector('.page-notice');
      expect(notice?.getAttribute('role')).toBe('status');
      expect(textOf(notice)).toBe(
        'Distill could not confirm that its sign-in at Telegram has ended. If "Klacks Distill (read-only)" is still listed in Telegram under Settings › Devices, end it there.',
      );
    });

    it('says the same after the next reload of the list, and clears it with the next action', async () => {
      await open([telegram(), telegram({ id: 't-2', displayName: 'Zweites' })]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await renderAll(fixture);
      http.expectOne({ method: 'DELETE', url: ACCOUNT }).flush(null, { ...NO_CONTENT, headers: { 'X-Distill-Remote-Logout': 'failed' } });
      answerList([telegram({ id: 't-2', displayName: 'Zweites' })]);
      await renderAll(fixture);
      expect(textOf(host.querySelector('.page-notice'))).toContain('Settings › Devices');

      button(rows()[0], 'test-button')?.click();
      await settle(fixture);
      expect(textOf(host.querySelector('.page-notice'))).toBe('');
      http.expectOne({ method: 'POST', url: '/api/source-accounts/t-2/test' }).flush({ ok: true, kind: 'Connected', messageCount: null });
      answerList([telegram({ id: 't-2', displayName: 'Zweites' })]);
    });
  });

  describe('the page intro', () => {
    it('names the Telegram exception and never claims that nothing is sent at all', async () => {
      await open([telegram()]);

      const intro = textOf(host.querySelector('#mailboxes-intro'));
      expect(intro).toContain('The one exception is Telegram');
      expect(intro).not.toContain('never sends anything');
    });
  });
});
