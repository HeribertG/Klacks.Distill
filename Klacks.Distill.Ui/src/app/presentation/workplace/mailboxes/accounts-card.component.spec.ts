// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { ApplicationRef } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbConfig, NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';

import { sessionExpiredInterceptor } from '../../../application/session/session-expired.interceptor';
import { SessionService } from '../../../application/session/session.service';
import { formatTimestamp } from '../../../domain/helpers/date-format.helper';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { SECRET_KEY, settle, textOf, typeInto } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../testing/username-hint.testing';
import { modalAccessibleName, renderAll } from '../../../testing/real-modal.testing';
import { ToastService } from '../../toast/toast.service';
import { MailboxPasswordDialogComponent } from './mailbox-password-dialog/mailbox-password-dialog.component';
import { AccountsCardComponent } from './accounts-card.component';

const LIST = '/api/source-accounts';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

const account = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'a-1',
  displayName: 'Privat',
  host: 'imap.example.org',
  userName: 'ich@example.org',
  folder: 'INBOX',
  isEnabled: true,
  lastSyncUtc: '2026-11-26T09:00:00Z',
  lastError: null,
  authKind: 'Password',
  needsSignIn: false,
  kind: 'Imap',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  ...overrides,
});

const MICROSOFT = account({
  id: 'm-1',
  displayName: 'Outlook',
  host: 'outlook.office365.com',
  userName: 'me@outlook.com',
  authKind: 'MicrosoftOAuth',
});

const withoutAnimation = (): NgbConfig => Object.assign(new NgbConfig(), { animation: false });

describe('AccountsCardComponent', () => {
  let fixture: ComponentFixture<AccountsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = (endSessionOn401 = false): void => {
    TestBed.configureTestingModule({
      imports: [AccountsCardComponent],
      providers: [
        provideHttpClient(...(endSessionOn401 ? [withInterceptors([sessionExpiredInterceptor])] : [])),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        { provide: NgbConfig, useFactory: withoutAnimation },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AccountsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    if (endSessionOn401) vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    fixture.detectChanges();
  };

  const open = async (accounts: readonly SourceAccountSummary[] = [account()], endSessionOn401 = false): Promise<void> => {
    create(endSessionOn401);
    http.expectOne({ method: 'GET', url: LIST }).flush(accounts);
    await settle(fixture);
  };

  const render = async (): Promise<void> => {
    TestBed.inject(ApplicationRef).tick();
    await settle(fixture);
    TestBed.inject(ApplicationRef).tick();
  };

  const nextFrame = (): Promise<void> => new Promise((resolve) => requestAnimationFrame(() => resolve()));
  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.mailbox-row'));
  const cells = (row: HTMLElement): HTMLElement[] =>
    ['.name', '.address', '.sign-in', '.last-sync', '.state-cell'].map((selector) => row.querySelector(selector) as HTMLElement);
  const rowStatus = (row: HTMLElement): string => textOf(row.querySelector('[role="status"]'));
  const button = (row: HTMLElement, cssClass: string): HTMLButtonElement => row.querySelector(`button.${cssClass}`) as HTMLButtonElement;
  const pageAlert = (): string => textOf(host.querySelector('.page-alert'));
  const inModal = <T extends HTMLElement>(selector: string): T => document.body.querySelector(selector) as T;
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);
  const pending = (url: string): ReturnType<typeof http.match> => http.match(url).filter((request) => !request.cancelled);
  const answerList = (accounts: readonly SourceAccountSummary[] = [account()]): void => {
    pending(LIST).forEach((request) => request.flush(accounts));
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

  describe('structure', () => {
    it('has a heading, an intro that says the mailboxes are only read, and an alert region from the start', async () => {
      await open();

      expect(textOf(host.querySelector('h3'))).toBe('Accounts');
      expect(host.querySelector('h1')).toBeNull();
      expect(textOf(host.querySelector('#mailboxes-intro'))).toContain('only reads these mailboxes');
      expect(textOf(host.querySelector('#mailboxes-intro'))).toContain('It never sends a message there and changes nothing there');
      expect(textOf(host.querySelector('#mailboxes-intro'))).toContain('The one exception is Telegram');
      expect(textOf(host.querySelector('#mailboxes-intro'))).toContain('asks Telegram to end a sign-in of its own when you remove the account');
      expect(textOf(host.querySelector('#mailboxes-intro'))).toContain('For mail, Slack, Mastodon, Hacker News, Discourse and Misskey the text of the messages can go to the AI provider');
      expect(textOf(host.querySelector('#mailboxes-intro'))).toContain('Telegram messages go to an AI only if you switch that on yourself for a Telegram account (with the mode icon, after a warning); until then a Telegram account runs without AI.');
      expect(host.querySelector('.page-alert')?.getAttribute('role')).toBe('alert');
      expect(pageAlert()).toBe('');
    });

    it('has a plus icon to add an account in the head of the card, with a tooltip and an accessible name but no text', async () => {
      await open();

      const add = host.querySelector('.card-head button.add-mailbox') as HTMLButtonElement;
      expect(add.getAttribute('title')).toBe('Add account');
      expect(add.getAttribute('aria-label')).toBe('Add account');
      expect(textOf(add)).toBe('');
      expect(add.querySelector('svg')).not.toBeNull();
    });

    it('offers the button to add a mailbox also when there is none yet, marked as the next step', async () => {
      await open([]);

      expect(host.querySelector('button.add-mailbox')).not.toBeNull();
      expect(host.querySelector('button.add-mailbox')?.classList.contains('tone-attention')).toBe(true);
    });

    it('does not mark the add button when an account exists', async () => {
      await open();

      expect(host.querySelector('button.add-mailbox')?.classList.contains('tone-attention')).toBe(false);
    });

    it('says that it is loading until the list is in', async () => {
      create();
      await settle(fixture);
      expect(textOf(host.querySelector('.list-status'))).toBe('Loading …');

      http.expectOne({ method: 'GET', url: LIST }).flush([account()]);
      await settle(fixture);

      expect(textOf(host.querySelector('.list-status'))).toBe('');
    });

    it('says that there is no mailbox yet', async () => {
      await open([]);

      expect(host.querySelector('table')).toBeNull();
      expect(textOf(host.querySelector('.empty'))).toContain('No account is set up yet');
    });

    it('names a failed load and offers to load again', async () => {
      create();
      http.expectOne({ method: 'GET', url: LIST }).error(new ProgressEvent('error'));
      await settle(fixture);

      expect(textOf(host.querySelector('.load-error'))).toContain('Distill does not answer');
      expect(host.querySelector('.load-error')?.getAttribute('role')).toBe('alert');
      expect(host.querySelector('.empty')).toBeNull();

      (host.querySelector('.load-error button') as HTMLButtonElement).click();
      await settle(fixture);
      http.expectOne({ method: 'GET', url: LIST }).flush([account()]);
      await settle(fixture);

      expect(host.querySelector('.load-error')).toBeNull();
      expect(rows().length).toBe(1);
    });
  });

  describe('the list', () => {
    it('shows name, mail address, kind of sign-in with the server, last read time and state per mailbox', async () => {
      await open();

      expect(host.querySelector('table')).toBeNull();
      const row = cells(rows()[0]);
      expect(textOf(row[0])).toBe('Privat');
      expect(textOf(row[1])).toBe('ich@example.org');
      expect(textOf(row[2])).toBe('Mail with password Server: imap.example.org');
      expect(textOf(row[3])).toBe(formatTimestamp('2026-11-26T09:00:00Z', 'en'));
      expect(textOf(row[4])).toBe('OK');
    });

    it('shows a state dot per row with its state in words, a different mark for a fine, a failed and a switched-off account', async () => {
      await open([
        account(),
        account({ id: 'a-2', needsSignIn: true, lastError: 'SignInRequired' }),
        account({ id: 'a-3', isEnabled: false }),
      ]);

      const dots = rows().map((row) => row.querySelector('app-status-dot .status-dot') as HTMLElement);
      expect(dots.every((dot) => dot.getAttribute('aria-hidden') === 'true')).toBe(true);
      expect(rows().map((row) => textOf(row.querySelector('.state')))).toEqual(['OK', 'New sign-in needed', 'switched off, not read']);
      expect(dots.map((dot) => dot.getAttribute('title'))).toEqual(['OK', 'New sign-in needed', 'switched off, not read']);
      expect(dots.map((dot) => Array.from(dot.classList).find((name) => name.startsWith('dot-')))).toEqual(['dot-ok', 'dot-danger', 'dot-off']);
      expect(new Set(dots.map((dot) => dot.querySelector('svg')?.getAttribute('data-icon'))).size).toBe(3);
    });

    it('has only icon commands in a row, each with a tooltip equal to its accessible name and no text', async () => {
      await open([account(), MICROSOFT]);

      for (const row of rows()) {
        const commands = Array.from(row.querySelectorAll<HTMLButtonElement>('.actions button'));
        expect(commands.length).toBeGreaterThan(2);
        expect(commands.every((command) => !!command.getAttribute('title') && command.getAttribute('title') === command.getAttribute('aria-label'))).toBe(true);
        expect(commands.every((command) => textOf(command) === '' && command.querySelector('svg') !== null)).toBe(true);
      }
    });

    it('says when the last attempt to read the mailbox failed, next to its time', async () => {
      await open([account({ lastError: 'AuthenticationException' })]);

      expect(textOf(cells(rows()[0])[3])).toBe(`${formatTimestamp('2026-11-26T09:00:00Z', 'en')}, without success`);
    });

    it('shows a Slack warning with its own sentence and without "without success" next to the time', async () => {
      await open([
        account({ kind: 'Slack', authKind: 'SlackUserToken', host: 'team.slack.com', userName: 'anna', folder: '', lastError: 'SlackSearchUnavailable' }),
      ]);

      expect(textOf(cells(rows()[0])[3])).toBe(formatTimestamp('2026-11-26T09:00:00Z', 'en'));
      expect(textOf(cells(rows()[0])[4])).toContain('Mentions are off for now');
      expect(cells(rows()[0])[4].querySelector('.state.attention')).toBeNull();
    });

    it('shows a mailbox that skipped a mail after three failed passes as a warning: its own sentence, no "without success", no attention mark', async () => {
      await open([account({ lastError: 'MailSkippedAfterFailedPasses' })]);

      expect(textOf(cells(rows()[0])[3])).toBe(formatTimestamp('2026-11-26T09:00:00Z', 'en'));
      expect(textOf(cells(rows()[0])[4])).toContain('A mail could not be processed three times in a row. Distill filed it as failed and reads on.');
      expect(textOf(cells(rows()[0])[4])).not.toContain('MailSkippedAfterFailedPasses');
      expect(cells(rows()[0])[4].querySelector('.state.attention')).toBeNull();
    });

    it('shows "never" for a mailbox that was not read yet', async () => {
      await open([account({ lastSyncUtc: null })]);

      expect(textOf(cells(rows()[0])[3])).toBe('never');
      expect(textOf(cells(rows()[0])[4])).toContain('not read yet');
    });

    it('shows a Microsoft mailbox as Microsoft, without a server and without a password action', async () => {
      await open([account(), MICROSOFT]);

      const microsoft = rows()[1];
      expect(textOf(cells(microsoft)[2])).toBe('Mail with Microsoft');
      expect(button(microsoft, 'password-button')).toBeNull();
      expect(button(microsoft, 'test-button')).not.toBeNull();
      expect(button(microsoft, 'delete-button')).not.toBeNull();
      expect(button(rows()[0], 'password-button')).not.toBeNull();
    });

    it('offers a new sign-in for every Microsoft mailbox and none for a password mailbox', async () => {
      await open([account(), MICROSOFT]);

      const action = button(rows()[1], 'sign-in-button');
      expect(textOf(action)).toBe('');
      expect(action.getAttribute('title')).toBe('Sign "Outlook" in with Microsoft again');
      expect(action.getAttribute('aria-label')).toBe('Sign "Outlook" in with Microsoft again');
      expect(action.classList.contains('tone-attention')).toBe(false);
      expect(button(rows()[0], 'sign-in-button')).toBeNull();
    });

    it('highlights the new sign-in of a Microsoft mailbox that needs one', async () => {
      await open([account({ ...MICROSOFT, needsSignIn: true })]);

      expect(button(rows()[0], 'sign-in-button').classList.contains('tone-attention')).toBe(true);
    });

    it('shows for every Microsoft mailbox whether "Open in Outlook" is set up and offers its setup as an icon command', async () => {
      await open([
        account(),
        account({ ...MICROSOFT, id: 'm-1', mailOpenLinkState: 'NotSetUp' }),
        account({ ...MICROSOFT, id: 'm-2', mailOpenLinkState: 'Enabled' }),
        account({ ...MICROSOFT, id: 'm-3', mailOpenLinkState: 'NeedsRenewal' }),
        account({ ...MICROSOFT, id: 'm-4' }),
      ]);

      const [password, notSetUp, enabled, needsRenewal, older] = rows();
      expect(password.querySelector('.open-links-state')).toBeNull();
      expect(button(password, 'open-links-button')).toBeNull();
      expect(textOf(notSetUp.querySelector('.open-links-state'))).toBe('Open in Outlook: not set up');
      expect(textOf(enabled.querySelector('.open-links-state'))).toBe('Open in Outlook: set up');
      expect(textOf(needsRenewal.querySelector('.open-links-state'))).toBe('Open in Outlook: needs to be set up again');
      expect(textOf(older.querySelector('.open-links-state'))).toBe('Open in Outlook: not set up');
      expect(needsRenewal.querySelector('.open-links-state.attention')).not.toBeNull();
      expect(notSetUp.querySelector('.open-links-state.attention')).toBeNull();

      const action = button(notSetUp, 'open-links-button');
      expect(textOf(action)).toBe('');
      expect(action.getAttribute('title')).toBe('Set up opening in Outlook for "Outlook"');
      expect(action.getAttribute('aria-label')).toBe('Set up opening in Outlook for "Outlook"');
      expect(action.classList.contains('tone-attention')).toBe(false);
      expect(button(enabled, 'open-links-button').getAttribute('aria-label')).toBe('Set up opening in Outlook again for "Outlook"');
      expect(button(needsRenewal, 'open-links-button').classList.contains('tone-attention')).toBe(true);
      expect(button(older, 'open-links-button').disabled).toBe(false);
    });

    it('says when the notes of a Microsoft mailbox open the inbox, and offers the ask switch only while the links are not set up', async () => {
      await open([
        account({ ...MICROSOFT, id: 'm-1', mailOpenLinkState: 'NotSetUp', mailOpenLinksDeclined: true }),
        account({ ...MICROSOFT, id: 'm-2', mailOpenLinkState: 'Enabled' }),
        account({ ...MICROSOFT, id: 'm-3', mailOpenLinkState: 'NeedsRenewal' }),
        account({ id: 'a-2' }),
      ]);

      const [declined, enabled, needsRenewal, password] = rows();
      expect(textOf(declined.querySelector('.open-links-state'))).toBe('Open in Outlook: not set up, notes open the inbox');
      expect(declined.querySelector<HTMLInputElement>('#open-links-ask-m-1')?.checked).toBe(false);
      expect(enabled.querySelector('#open-links-ask-m-2')).toBeNull();
      expect(needsRenewal.querySelector<HTMLInputElement>('#open-links-ask-m-3')?.checked).toBe(true);
      expect(password.querySelector('app-open-links-ask-switch')).toBeNull();
    });

    it('shows the two step-back switches (read and answered) in every mail, Telegram and Slack row and in no other chat row', async () => {
      await open([
        account(),
        account({ ...MICROSOFT, id: 'm-1' }),
        account({ id: 's-1', displayName: 'Team Muster', host: 'team.slack.com', userName: 'anna', folder: '', authKind: 'SlackUserToken', kind: 'Slack' }),
        account({ id: 't-1', displayName: 'Telegram', host: '', userName: 'Anna 42', folder: '', authKind: 'TelegramSession', kind: 'Telegram' }),
        account({ id: 'd-1', displayName: 'Mastodon', host: 'mastodon.social', userName: 'anna@mastodon.social', folder: '', authKind: 'MastodonToken', kind: 'Mastodon' }),
      ]);

      expect(host.querySelectorAll('app-step-back-switch .step-back-switch').length).toBe(8);
      for (const id of ['a-1', 'm-1', 's-1', 't-1']) {
        expect(host.querySelector(`#step-back-${id}`)).not.toBeNull();
        expect(host.querySelector(`#step-back-answered-${id}`)).not.toBeNull();
      }
      expect(host.querySelector('#step-back-d-1')).toBeNull();
      expect(host.querySelector('#step-back-answered-d-1')).toBeNull();
    });

    it('does not let the open-link setup start while the mailbox needs a new sign-in', async () => {
      await open([account({ ...MICROSOFT, needsSignIn: true })]);

      expect(button(rows()[0], 'open-links-button').disabled).toBe(true);
      expect(button(rows()[0], 'open-links-button').getAttribute('title')).toBe('Open in Outlook for "Outlook": sign the mailbox in with Microsoft again first');
      expect(button(rows()[0], 'open-links-button').getAttribute('aria-label')).toBe('Open in Outlook for "Outlook": sign the mailbox in with Microsoft again first');
      expect(button(rows()[0], 'sign-in-button').disabled).toBe(false);
    });

    it('keeps the state cell of a Microsoft mailbox as it was', async () => {
      await open([account({ ...MICROSOFT, mailOpenLinkState: 'NeedsRenewal' })]);

      expect(textOf(cells(rows()[0])[4])).toBe('OK');
    });

    it('asks a mailbox whose sign-in ran out for a new sign-in', async () => {
      await open([account({ ...MICROSOFT, needsSignIn: true, lastError: 'SignInRequired' })]);

      expect(textOf(cells(rows()[0])[4])).toBe('New sign-in needed');
      expect(cells(rows()[0])[4].querySelector('.state.attention')).not.toBeNull();
    });

    it('says in plain words what a known last error means', async () => {
      await open([account({ lastError: 'MicrosoftSignInUnreachable' })]);

      expect(textOf(cells(rows()[0])[4])).toBe('Microsoft could not be reached at the last pass');
    });

    it('points to "Advanced" when Microsoft rejected the application id at the last pass', async () => {
      await open([account({ lastError: 'MicrosoftSignInAppRejected' })]);

      expect(textOf(cells(rows()[0])[4])).toBe('Microsoft rejects the application id, see "Advanced"');
      expect(cells(rows()[0])[4].querySelector('.state.attention')).not.toBeNull();
    });

    it('says plainly that something went wrong for an unknown last error and keeps the type name as small print', async () => {
      await open([account({ lastError: 'ImapProtocolException' })]);

      expect(textOf(cells(rows()[0])[4])).toContain('Distill could not read this account at the last pass.');
      expect(textOf(cells(rows()[0])[4].querySelector('.error-detail'))).toBe('Error type (for support): ImapProtocolException');
    });

    it('shows foreign text as plain text: no markup, no mail link', async () => {
      await open([account({ displayName: '<img src=x onerror=alert(1)> <b>Privat</b>', userName: '<script>x</script>a@b.c', host: '<i>host</i>' })]);

      expect(textOf(cells(rows()[0])[0])).toBe('<img src=x onerror=alert(1)> <b>Privat</b>');
      expect(textOf(cells(rows()[0])[1])).toBe('<script>x</script>a@b.c');
      expect(textOf(cells(rows()[0])[2])).toContain('<i>host</i>');
      expect(host.querySelector('tbody img, tbody b, tbody i, tbody script')).toBeNull();
      expect(host.querySelector('tbody a')).toBeNull();
    });

    it('gives every row a status region from the start, so that a change in it is announced', async () => {
      await open([account(), MICROSOFT]);

      for (const row of rows()) {
        expect(row.querySelector('[role="status"][aria-live="polite"]')).not.toBeNull();
        expect(rowStatus(row)).toBe('');
      }
    });

    it('gives each action a name that tells which mailbox it is for', async () => {
      await open();

      expect(button(rows()[0], 'test-button').getAttribute('aria-label')).toBe('Check the connection of "Privat"');
      expect(button(rows()[0], 'password-button').getAttribute('aria-label')).toBe('Change the password of "Privat"');
      expect(button(rows()[0], 'delete-button').getAttribute('aria-label')).toBe('Remove "Privat" from Distill');
    });
  });

  describe('the connection test', () => {
    const clickTest = async (row = 0): Promise<void> => {
      button(rows()[row], 'test-button').click();
      await settle(fixture);
    };

    it('says "checking" on that row only, keeps the other row usable, and starts no second test for the same mailbox', async () => {
      await open([account(), account({ id: 'a-2', displayName: 'Arbeit' })]);

      await clickTest(0);
      await clickTest(0);

      expect(rowStatus(rows()[0])).toBe('Checking … this can take up to 20 seconds.');
      expect(rowStatus(rows()[1])).toBe('');
      expect(button(rows()[0], 'test-button').disabled).toBe(true);
      expect(button(rows()[1], 'test-button').disabled).toBe(false);
      expect(http.match({ method: 'POST', url: '/api/source-accounts/a-1/test' }).length).toBe(1);
    });

    it('shows a working connection with the number of mails and reads the list again', async () => {
      await open();

      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: 42 });
      answerList();
      await settle(fixture);

      expect(rowStatus(rows()[0])).toBe('Connected. Distill can read the mailbox (42 mails in the inbox).');
      expect(rows()[0].querySelector('.result.result-ok')).not.toBeNull();
      expect(button(rows()[0], 'test-button').disabled).toBe(false);
    });

    it.each([
      ['AuthenticationFailed', 'The mail server rejected the password. Many providers require a separate app password'],
      ['ServerUnreachable', 'The mail server cannot be reached.'],
      ['TlsFailed', 'The encrypted connection to the mail server could not be set up.'],
      ['FolderNotFound', 'does not exist on the mail server'],
      ['Failed', 'The connection failed for another reason.'],
      ['SignInRequired', 'The Microsoft sign-in of this mailbox has expired.'],
      ['SignInNotConfigured', 'The Microsoft sign-in is switched off on this installation'],
      ['SignInServiceUnreachable', "Microsoft's sign-in service cannot be reached right now."],
      ['SignInAppRejected', 'If your own application id is entered under Settings › Accounts › "Advanced", check it there'],
    ])('puts %s in plain words and marks it as not working', async (kind, text) => {
      await open();

      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: false, kind, messageCount: null });
      answerList();
      await settle(fixture);

      expect(rowStatus(rows()[0])).toContain(text);
      expect(rows()[0].querySelector('.result.result-failed')).not.toBeNull();
    });

    it('names what Hostpoint wants instead of the general app-password sentence when Hostpoint rejects the password', async () => {
      const hostpoint = account({ host: 'imap.mail.hostpoint.ch', userName: 'name@hostpoint.ch' });
      await open([hostpoint]);

      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      answerList([hostpoint]);
      await settle(fixture);

      expect(rowStatus(rows()[0])).toBe(
        'The mail server rejected the password. Use the password you set for this e-mail address in the Hostpoint Control Panel. The user name is the full e-mail address.',
      );
    });

    it('names what Hostpoint wants in the state of a mailbox whose last pass was refused, and the general sentence elsewhere', async () => {
      await open([
        account({ host: 'imap.mail.hostpoint.ch', lastError: 'AuthenticationException' }),
        account({ id: 'a-2', lastError: 'AuthenticationException' }),
      ]);

      expect(textOf(rows()[0].querySelector('.state'))).toBe(
        'At the last pass the sign-in at the mail server did not work. Check the password and the encryption. Use the password you set for this e-mail address in the Hostpoint Control Panel. The user name is the full e-mail address.',
      );
      expect(textOf(rows()[1].querySelector('.state'))).toContain('many providers need an app password');
    });

    it('offers the deliberate release after the sign-in halt, and no release after another failure', async () => {
      await open();

      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      answerList();
      await settle(fixture);
      expect(rows()[0].querySelector('[data-testid="sign-in-halt-release"]')).toBeNull();

      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: false, kind: 'SignInHalted', messageCount: null });
      answerList();
      await settle(fixture);

      expect(rowStatus(rows()[0])).toContain('The provider rejected the password three times.');
      const release = rows()[0].querySelector<HTMLButtonElement>('[data-testid="sign-in-halt-release"]');
      expect(textOf(release)).toBe('Try once more anyway');
      release?.click();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/sign-in-halt/release' }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);
      expect(rowStatus(rows()[0])).toContain('One more try is released.');
      expect(rows()[0].querySelector('[data-testid="sign-in-halt-release"]')).toBeNull();
    });

    it('says that Distill does not answer when the test request fails', async () => {
      await open();

      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).error(new ProgressEvent('error'));
      await settle(fixture);

      expect(rowStatus(rows()[0])).toContain('Distill does not answer');
    });

    it('says in one plain sentence that an old error is still listed although the check worked', async () => {
      await open([account({ lastError: 'AuthenticationException' })]);

      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: 5 });
      answerList([account({ lastError: 'AuthenticationException' })]);
      await settle(fixture);

      expect(rowStatus(rows()[0])).toContain('The check worked, but the list still shows an old error.');
    });

    it('does not say that when the list is clean after the check', async () => {
      await open([account({ lastError: 'AuthenticationException' })]);

      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: 5 });
      answerList([account({ lastError: null })]);
      await settle(fixture);

      expect(rowStatus(rows()[0])).not.toContain('old error');
    });

    const slackAccount = (lastError: string): SourceAccountSummary =>
      account({ kind: 'Slack', authKind: 'SlackUserToken', host: 'team.slack.com', userName: 'anna', folder: '', lastError });

    it('says nothing about an old error when a Slack account only carries a warning and the check worked', async () => {
      await open([slackAccount('SlackSearchUnavailable')]);

      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: null });
      answerList([slackAccount('SlackSearchUnavailable')]);
      await settle(fixture);

      expect(host.querySelector('.result-note')).toBeNull();
    });

    it('says in Slack words that the error of the last pass stays until a pass reads the account again', async () => {
      await open([slackAccount('SlackUnavailable')]);

      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: null });
      answerList([slackAccount('SlackUnavailable')]);
      await settle(fixture);

      const note = textOf(host.querySelector('.result-note'));
      expect(note).toBe(
        'The check worked, but the list still shows the error of the last pass. The check does not change it; it goes away once a pass has read this account again without an error.',
      );
      expect(note).not.toContain('password');
    });

    it('puts one page message about a mailbox that is gone, which stays after the list is read again', async () => {
      await open([account(), account({ id: 'a-2', displayName: 'Arbeit' })]);

      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush(null, { status: 404, statusText: 'Not Found' });
      answerList([account({ id: 'a-2', displayName: 'Arbeit' })]);
      await settle(fixture);

      expect(pageAlert()).toBe('This account no longer exists in Distill. The list has been reloaded.');
      expect(rows().map((row) => textOf(cells(row)[0]))).toEqual(['Arbeit']);
    });

    it('drops the page message when the next action starts, also adding a mailbox', async () => {
      await open([account(), account({ id: 'a-2', displayName: 'Arbeit' })]);
      await clickTest();
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush(null, { status: 404, statusText: 'Not Found' });
      answerList([account({ id: 'a-2', displayName: 'Arbeit' })]);
      await settle(fixture);
      expect(pageAlert()).not.toBe('');

      (host.querySelector('.add-mailbox') as HTMLButtonElement).click();
      await render();

      expect(pageAlert()).toBe('');
    });
  });

  describe('changing the password', () => {
    const openDialog = async (): Promise<NgbModalRef> => {
      const refs: NgbModalRef[] = [];
      const subscription = TestBed.inject(NgbModal).activeInstances.subscribe((instances) => refs.push(...instances));
      button(rows()[0], 'password-button').click();
      await render();
      subscription.unsubscribe();
      return refs[refs.length - 1];
    };
    const dialogOf = (ref: NgbModalRef): MailboxPasswordDialogComponent => ref.componentInstance as MailboxPasswordDialogComponent;
    const passwordField = (): HTMLInputElement => inModal<HTMLInputElement>('#mailbox-password');

    it('opens a dialog on the service of the page, with the mailbox in the title and an empty password field', async () => {
      await open();

      const ref = await openDialog();

      expect(textOf(inModal('.modal-title'))).toBe('Change the password of "Privat"');
      expect(passwordField().value).toBe('');
      expect(passwordField().type).toBe('password');
      expect(passwordField().getAttribute('autocomplete')).toBe('new-password');
      expectPasswordManagerOptOut(inModal('ngb-modal-window'), true);
      expectUsernameHint(inModal('ngb-modal-window'), 'ich@example.org');
      expect(inModal('ngb-modal-window')?.getAttribute('aria-labelledby')).toBe('mailbox-password-title');
      expect(dialogOf(ref).password()).toBe('');
    });

    it('stores the password, tests the connection, and the row shows that test; no text anywhere holds the password', async () => {
      await open();
      const ref = await openDialog();
      typeInto(passwordField(), SECRET_KEY);
      await render();

      inModal<HTMLButtonElement>('#mailbox-password-submit').click();
      await render();

      expect(passwordField().value).toBe('');
      expect(dialogOf(ref).password()).toBe('');
      expect(button(rows()[0], 'test-button').disabled).toBe(true);
      expect(button(rows()[0], 'delete-button').disabled).toBe(true);
      expect(rowStatus(rows()[0])).toContain('Checking');
      const put = http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-1/password' });
      expect(put.request.body).toEqual({ password: SECRET_KEY });
      put.flush(null, NO_CONTENT);
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: 2 });
      answerList();
      await render();

      expect(toastTexts()).toEqual(['The new password for "Privat" is stored and the connection works.']);
      expect(document.body.querySelector('ngb-modal-window')).toBeNull();
      expect(rowStatus(rows()[0])).toBe('Connected. Distill can read the mailbox (2 mails in the inbox).');
      expect(document.body.innerHTML).not.toContain(SECRET_KEY);
    });

    it('empties the password when Esc closes the dialog', async () => {
      await open();
      const dialog = dialogOf(await openDialog());
      typeInto(passwordField(), SECRET_KEY);
      await render();
      expect(dialog.password()).toBe(SECRET_KEY);

      inModal('ngb-modal-window').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await nextFrame();
      await render();

      expect(document.body.querySelector('ngb-modal-window')).toBeNull();
      expect(dialog.password()).toBe('');
      expect(document.body.innerHTML).not.toContain(SECRET_KEY);
    });

    it('empties the password when a click on the backdrop closes the dialog', async () => {
      await open();
      const dialog = dialogOf(await openDialog());
      typeInto(passwordField(), SECRET_KEY);
      await render();
      expect(dialog.password()).toBe(SECRET_KEY);

      inModal('ngb-modal-window').dispatchEvent(new MouseEvent('click', { bubbles: true }));
      await render();

      expect(document.body.querySelector('ngb-modal-window')).toBeNull();
      expect(dialog.password()).toBe('');
    });

    it('does not close while the password is being saved and checked, neither with Esc nor with the backdrop', async () => {
      await open();
      await openDialog();
      typeInto(passwordField(), SECRET_KEY);
      await render();
      inModal<HTMLButtonElement>('#mailbox-password-submit').click();
      await render();

      inModal('ngb-modal-window').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      inModal('ngb-modal-window').dispatchEvent(new MouseEvent('click', { bubbles: true }));
      await nextFrame();
      await render();

      expect(document.body.querySelector('ngb-modal-window')).not.toBeNull();
      http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-1/password' }).flush(null, NO_CONTENT);
      http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: 2 });
      answerList();
      await render();
      expect(document.body.querySelector('ngb-modal-window')).toBeNull();
    });
  });

  describe('when the dialog leaves by itself', () => {
    const startChange = async (endSessionOn401 = false): Promise<void> => {
      await open([account()], endSessionOn401);
      button(rows()[0], 'password-button').click();
      await render();
      typeInto(inModal<HTMLInputElement>('#mailbox-password'), SECRET_KEY);
      await render();
      inModal<HTMLButtonElement>('#mailbox-password-submit').click();
      await render();
    };

    it('is gone with a 404: the dialog closes and the page says that the mailbox is gone', async () => {
      await startChange();

      http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-1/password' }).flush(null, { status: 404, statusText: 'Not Found' });
      answerList([]);
      await render();

      expect(document.body.querySelector('ngb-modal-window')).toBeNull();
      expect(pageAlert()).toBe('This account no longer exists in Distill. The list has been reloaded.');
    });

    it('is closed by the session interceptor when the session ends during the save (401), although the dialog is busy', async () => {
      await startChange(true);
      expect(document.body.querySelector('ngb-modal-window')).not.toBeNull();

      http.expectOne({ method: 'PUT', url: '/api/source-accounts/a-1/password' }).flush(null, { status: 401, statusText: 'Unauthorized' });
      await render();

      expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
      expect(document.body.querySelector('ngb-modal-window')).toBeNull();
    });

    it('closes when the page ends during the save (browser back), and the password is gone', async () => {
      await startChange();
      const ref = TestBed.inject(NgbModal);
      expect(ref.hasOpenModals()).toBe(true);

      fixture.destroy();
      await renderAll(fixture);

      expect(document.body.querySelector('ngb-modal-window')).toBeNull();
      expect(document.body.innerHTML).not.toContain(SECRET_KEY);
    });
  });

  describe('a password mailbox on a Microsoft server', () => {
    const OLD_MICROSOFT = account({ id: 'p-1', displayName: 'Firma', host: 'outlook.office365.com', userName: 'ich@firma.example.com' });
    const PROPOSAL = '/api/mailbox-settings/proposal';
    const askToSwitch = async (configured: boolean | 'fails'): Promise<void> => {
      button(rows()[0], 'switch-microsoft-button').click();
      await render();
      const proposal = http.expectOne({ method: 'POST', url: PROPOSAL });
      expect(proposal.request.body).toEqual({ address: 'ich@firma.example.com' });
      if (configured === 'fails') {
        proposal.flush(null, { status: 500, statusText: 'Server Error' });
      } else {
        proposal.flush({
          address: 'ich@firma.example.com',
          domain: 'firma.example.com',
          kind: 'Microsoft',
          source: 'Derived',
          providerName: null,
          host: null,
          port: null,
          useSsl: null,
          userName: 'ich@firma.example.com',
          appPasswordLikely: false,
          microsoftSignInConfigured: configured,
        });
      }
      await render();
    };

    it('offers the Microsoft sign-in instead of a password change', async () => {
      await open([OLD_MICROSOFT]);

      expect(rows()[0].querySelector('.password-button')).toBeNull();
      const switchButton = button(rows()[0], 'switch-microsoft-button');
      expect(textOf(switchButton)).toBe('');
      expect(switchButton.getAttribute('title')).toBe('Sign in "Firma" with Microsoft');
      expect(switchButton.getAttribute('aria-label')).toBe('Sign in "Firma" with Microsoft');
    });

    it('explains first, never shows a password field, and sends nothing on cancel', async () => {
      await open([OLD_MICROSOFT]);

      await askToSwitch(true);

      expect(modalAccessibleName()).toBe('Sign in with Microsoft?');
      const body = textOf(inModal('.modal-body'));
      expect(body).toContain('Microsoft mailboxes do not accept a password in Distill');
      expect(body).toContain('removes the entry "Firma" first, with its notes');
      expect(document.body.querySelector('ngb-modal-window input[type="password"]')).toBeNull();
      inModal<HTMLButtonElement>('.modal-footer .cancel-btn').click();
      await render();
      http.expectNone({ method: 'DELETE', url: '/api/source-accounts/p-1' });
    });

    it('removes the old entry after the confirmation and starts the Microsoft sign-in for the same address', async () => {
      await open([OLD_MICROSOFT]);

      await askToSwitch(true);
      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await render();
      http.expectOne({ method: 'DELETE', url: '/api/source-accounts/p-1' }).flush(null, NO_CONTENT);
      answerList([]);
      await render();

      const start = http.expectOne({ method: 'POST', url: '/api/microsoft-sign-ins' });
      expect(start.request.body).toEqual({ displayName: 'Firma', mailboxAddress: 'ich@firma.example.com' });
      expect(textOf(inModal('.modal-title'))).toContain('Firma');
      expect(document.body.querySelector('ngb-modal-window input[type="password"]')).toBeNull();
      start.flush(null, { status: 409, statusText: 'Conflict' });
      await render();
    });

    it('removes nothing and says why when the Microsoft sign-in is not set up', async () => {
      await open([OLD_MICROSOFT]);

      await askToSwitch(false);

      expect(document.body.querySelector('ngb-modal-window')).toBeNull();
      expect(pageAlert()).toContain('Microsoft mailboxes do not accept a password in Distill');
      expect(pageAlert()).toContain('That sign-in is switched off on this installation. It is switched on under Settings › Accounts › "Advanced".');
      http.expectNone({ method: 'DELETE', url: '/api/source-accounts/p-1' });
      expect(rows().length).toBe(1);
    });

    it('removes nothing when it cannot check whether the Microsoft sign-in is switched on', async () => {
      await open([OLD_MICROSOFT]);

      await askToSwitch('fails');

      expect(document.body.querySelector('ngb-modal-window')).toBeNull();
      expect(pageAlert()).toContain('Nothing was changed');
      http.expectNone({ method: 'DELETE', url: '/api/source-accounts/p-1' });
    });

    it('starts no sign-in when the old entry could not be removed', async () => {
      await open([OLD_MICROSOFT]);

      await askToSwitch(true);
      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await render();
      http.expectOne({ method: 'DELETE', url: '/api/source-accounts/p-1' }).flush(null, { status: 500, statusText: 'Server Error' });
      await render();

      http.expectNone({ method: 'POST', url: '/api/microsoft-sign-ins' });
      expect(pageAlert()).toContain('That did not work');
    });
  });

  describe('deleting', () => {
    const clickDelete = async (): Promise<void> => {
      button(rows()[0], 'delete-button').click();
      await render();
    };

    it('asks first and says exactly what happens, with the name of the mailbox as plain text', async () => {
      await open([account({ displayName: '<b>Privat</b>' })]);

      await clickDelete();

      const body = textOf(inModal('.modal-body'));
      expect(textOf(inModal('.modal-title'))).toBe('Remove the mailbox from Distill?');
      expect(body).toContain('"<b>Privat</b>" is removed from Distill');
      expect(body).toContain('all notes and all stored and given-up mails of this mailbox');
      expect(body).toContain('cannot be undone in Distill');
      expect(body).toContain('Nothing is deleted or changed in the mailbox itself');
      expect(inModal('.modal-body b')).toBeNull();
      expect(modalAccessibleName()).toBe('Remove the mailbox from Distill?');
      http.expectNone({ method: 'DELETE', url: '/api/source-accounts/a-1' });
    });

    it('closes the question when the page ends', async () => {
      await open();
      await clickDelete();

      fixture.destroy();
      await renderAll(fixture);

      expect(document.body.querySelector('ngb-modal-window')).toBeNull();
      http.expectNone({ method: 'DELETE', url: '/api/source-accounts/a-1' });
    });

    it('sends nothing when the question is answered with cancel', async () => {
      await open();
      await clickDelete();

      inModal<HTMLButtonElement>('.modal-footer .cancel-btn').click();
      await render();

      http.expectNone({ method: 'DELETE', url: '/api/source-accounts/a-1' });
      expect(document.body.querySelector('ngb-modal-window')).toBeNull();
      expect(button(rows()[0], 'delete-button').disabled).toBe(false);
    });

    it('deletes after the confirmation, shows a toast and reads the list again', async () => {
      await open();
      await clickDelete();

      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await render();
      expect(button(rows()[0], 'delete-button').disabled).toBe(true);
      http.expectOne({ method: 'DELETE', url: '/api/source-accounts/a-1' }).flush(null, NO_CONTENT);
      answerList([]);
      await render();

      expect(toastTexts()).toEqual(['"Privat" has been removed from Distill.']);
      expect(rows().length).toBe(0);
    });

    it('puts one page message about a mailbox that is gone on a 404', async () => {
      await open();
      await clickDelete();

      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await render();
      http.expectOne({ method: 'DELETE', url: '/api/source-accounts/a-1' }).flush(null, { status: 404, statusText: 'Not Found' });
      answerList([]);
      await render();

      expect(pageAlert()).toBe('This account no longer exists in Distill. The list has been reloaded.');
      expect(toastTexts()).toEqual([]);
    });

    it('shows a plain error on the page and keeps the mailbox when the delete fails', async () => {
      await open();
      await clickDelete();

      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await render();
      http.expectOne({ method: 'DELETE', url: '/api/source-accounts/a-1' }).flush(null, { status: 500, statusText: 'Server Error' });
      await render();

      expect(pageAlert()).toContain('That did not work');
      expect(rows().length).toBe(1);
      expect(button(rows()[0], 'delete-button').disabled).toBe(false);
    });
  });
});
