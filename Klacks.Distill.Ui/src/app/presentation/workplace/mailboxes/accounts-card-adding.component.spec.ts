// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { ApplicationRef } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbConfig, NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { MailboxesPageService } from '../../../application/mailboxes/mailboxes-page.service';
import { CLOCK } from '../../../application/polling/clock.token';
import { WAIT } from '../../../application/polling/wait.token';
import { sessionExpiredInterceptor } from '../../../application/session/session-expired.interceptor';
import { SessionService } from '../../../application/session/session.service';
import { MailboxProposal } from '../../../domain/models/mailboxes/mailbox-proposal.interface';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { MicrosoftSignInStart } from '../../../domain/models/microsoft/microsoft-sign-in-start.interface';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { expectUsernameHint } from '../../../testing/username-hint.testing';
import { ToastService } from '../../toast/toast.service';
import { AccountsCardComponent } from './accounts-card.component';
import { SlackAddDialogComponent } from './slack-add-dialog/slack-add-dialog.component';

const LIST = '/api/source-accounts';
const PROPOSAL = '/api/mailbox-settings/proposal';
const NEW_ID = '7f0c2d3e-0000-4000-8000-000000000001';
const SECRET = 'hunter2-mailbox-secret';
const START = '/api/microsoft-sign-ins';
const COMPLETE = '/api/microsoft-sign-ins/sign-in-1/complete';
const MANIFEST = '/api/slack/app-manifest';
const SLACK_CREATE = '/api/slack-accounts';
const SLACK_TOKEN = 'xoxp-1111-2222-3333-secret';
const SLACK_CREATED = { accountId: 's-1', workspaceName: 'Team Muster', workspaceDomain: 'team.slack.com', slackUserName: 'anna' };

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

const MICROSOFT_ACCOUNT = account({ id: 'm-1', displayName: 'Outlook', host: 'outlook.office365.com', userName: 'me@outlook.com', authKind: 'MicrosoftOAuth' });

const IMAP_PROPOSAL: MailboxProposal = {
  address: 'name@hostpoint.ch',
  domain: 'hostpoint.ch',
  kind: 'Imap',
  source: 'KnownProvider',
  providerName: 'Hostpoint',
  host: 'imap.mail.hostpoint.ch',
  port: 993,
  useSsl: true,
  userName: 'name@hostpoint.ch',
  appPasswordLikely: false,
  microsoftSignInConfigured: true,
};

const MICROSOFT_PROPOSAL: MailboxProposal = {
  ...IMAP_PROPOSAL,
  address: 'me@outlook.com',
  domain: 'outlook.com',
  kind: 'Microsoft',
  providerName: 'Outlook.com',
  host: null,
  port: null,
  useSsl: null,
  userName: 'me@outlook.com',
};

const STARTED: MicrosoftSignInStart = {
  signInId: 'sign-in-1',
  userCode: 'ABCD-EFGH',
  verificationUri: 'https://microsoft.com/devicelogin',
  expiresUtc: '2026-11-26T10:15:00Z',
  intervalSeconds: 5,
};

const withoutAnimation = (): NgbConfig => Object.assign(new NgbConfig(), { animation: false });

describe('AccountsCardComponent: adding and signing in', () => {
  let fixture: ComponentFixture<AccountsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let wait: ManualWait;

  const open = async (accounts: readonly SourceAccountSummary[] = [account()], endSessionOn401 = false): Promise<void> => {
    wait = new ManualWait();
    TestBed.configureTestingModule({
      imports: [AccountsCardComponent],
      providers: [
        provideHttpClient(...(endSessionOn401 ? [withInterceptors([sessionExpiredInterceptor])] : [])),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        { provide: NgbConfig, useFactory: withoutAnimation },
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => Date.parse('2026-11-26T10:00:00Z') },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AccountsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    if (endSessionOn401) vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: LIST }).flush(accounts);
    await settle(fixture);
  };

  const render = async (): Promise<void> => {
    TestBed.inject(ApplicationRef).tick();
    await settle(fixture);
    TestBed.inject(ApplicationRef).tick();
  };
  const nextFrame = (): Promise<void> => new Promise((resolve) => requestAnimationFrame(() => resolve()));
  const inModal = <T extends HTMLElement>(selector: string): T => document.body.querySelector(selector) as T;
  const modalOpen = (): boolean => document.body.querySelector('ngb-modal-window') !== null;
  const clickInModal = async (selector: string): Promise<void> => {
    inModal<HTMLButtonElement>(selector).click();
    await render();
  };
  const typeInModal = async (selector: string, value: string): Promise<void> => {
    typeInto(inModal<HTMLInputElement>(selector), value);
    await render();
  };
  const pressEscape = async (): Promise<void> => {
    inModal('ngb-modal-window').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await nextFrame();
    await render();
  };
  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.mailbox-row'));
  const answerList = (accounts: readonly SourceAccountSummary[]): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush(accounts));
  };
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);

  const openKindChoice = async (): Promise<void> => {
    (host.querySelector('button.add-mailbox') as HTMLButtonElement).click();
    await render();
  };
  const openAdd = async (): Promise<void> => {
    await openKindChoice();
    await clickInModal('#account-kind-mail');
    await nextFrame();
    await render();
  };
  const openSlack = async (): Promise<SlackAddDialogComponent> => {
    let refs: NgbModalRef[] = [];
    const subscription = TestBed.inject(NgbModal).activeInstances.subscribe((instances) => (refs = instances));
    await openKindChoice();
    await clickInModal('#account-kind-slack');
    await nextFrame();
    await render();
    subscription.unsubscribe();
    return refs[refs.length - 1].componentInstance as SlackAddDialogComponent;
  };
  const toSlackKeyStep = async (): Promise<void> => {
    http.expectOne({ method: 'GET', url: MANIFEST }).flush('display_information: {}');
    await render();
    await clickInModal('#slack-add-next');
    await clickInModal('#slack-add-next');
    await clickInModal('#slack-add-next');
  };
  const proposeAddress = async (proposal: MailboxProposal): Promise<void> => {
    await openAdd();
    await typeInModal('#mailbox-add-address', proposal.address);
    await clickInModal('#mailbox-add-next');
    http.expectOne({ method: 'POST', url: PROPOSAL }).flush(proposal);
    await render();
  };
  const startCreate = async (): Promise<TestRequest> => {
    await proposeAddress(IMAP_PROPOSAL);
    await clickInModal('#mailbox-add-server-next');
    await typeInModal('#mailbox-add-password', SECRET);
    await clickInModal('#mailbox-add-save');
    return http.expectOne({ method: 'POST', url: LIST });
  };
  const ask = async (): Promise<TestRequest> => {
    wait.elapse();
    await render();
    return http.expectOne({ method: 'POST', url: COMPLETE });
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

  describe('adding a password mailbox', () => {
    it('opens the add dialog, labelled by its title', async () => {
      await open();

      await openAdd();

      expect(textOf(inModal('.modal-title'))).toBe('Add mailbox');
      expect(inModal('ngb-modal-window').getAttribute('aria-labelledby')).toBe('mailbox-add-title');
    });

    it('creates and tests the mailbox; after "Done" the new mailbox stands in the list with the result of its test', async () => {
      await open([]);

      const create = await startCreate();
      create.flush(NEW_ID);
      await render();
      http.expectOne({ method: 'POST', url: `/api/source-accounts/${NEW_ID}/test` }).flush({ ok: true, kind: 'Connected', messageCount: 12 });
      answerList([account({ id: NEW_ID, displayName: 'name@hostpoint.ch', host: 'imap.mail.hostpoint.ch', userName: 'name@hostpoint.ch' })]);
      await render();
      await clickInModal('#mailbox-add-done');
      answerList([account({ id: NEW_ID, displayName: 'name@hostpoint.ch', host: 'imap.mail.hostpoint.ch', userName: 'name@hostpoint.ch' })]);
      await render();

      expect(modalOpen()).toBe(false);
      expect(rows().map((row) => textOf(row.querySelector('.name')))).toEqual(['name@hostpoint.ch']);
      expect(textOf(rows()[0].querySelector('[role="status"]'))).toBe('Connected. Distill can read the mailbox (12 mails in the inbox).');
      expect(document.body.innerHTML).not.toContain(SECRET);
    });

    it('does not close with Esc while the mailbox is being saved, and closes with Esc afterwards', async () => {
      await open();
      const create = await startCreate();

      await pressEscape();
      expect(modalOpen()).toBe(true);

      create.flush(null, { status: 422, statusText: 'Unprocessable Entity' });
      await render();
      await pressEscape();
      answerList([account()]);
      await render();
      expect(modalOpen()).toBe(false);
    });

    it('goes to the list after a duplicate and reads it again', async () => {
      await open();
      const create = await startCreate();
      create.flush(null, { status: 422, statusText: 'Unprocessable Entity' });
      await render();

      await clickInModal('#mailbox-add-to-list');

      expect(modalOpen()).toBe(false);
      expect(http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).length).toBe(1);
      answerList([account()]);
    });

    it('is closed by the session interceptor when the session ends during the save (401), although the dialog is busy', async () => {
      await open([account()], true);
      const create = await startCreate();

      create.flush(null, { status: 401, statusText: 'Unauthorized' });
      await render();

      expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
      expect(modalOpen()).toBe(false);
    });

    it('opens the password dialog of the new mailbox when its password was rejected', async () => {
      await open([]);
      const create = await startCreate();
      create.flush(NEW_ID);
      await render();
      http.expectOne({ method: 'POST', url: `/api/source-accounts/${NEW_ID}/test` }).flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      answerList([]);
      await render();

      await clickInModal('#mailbox-add-change-password');
      answerList([]);
      await render();

      expect(textOf(inModal('.modal-title'))).toBe('Change the password of "name@hostpoint.ch"');
      expect(inModal<HTMLInputElement>('#mailbox-password').value).toBe('');
      expectUsernameHint(inModal('ngb-modal-window'), 'name@hostpoint.ch');
    });
  });

  describe('adding a Microsoft mailbox', () => {
    it('opens the sign-in by code for the address, and after Microsoft confirmed shows a toast and reads the list again', async () => {
      await open([]);
      await proposeAddress(MICROSOFT_PROPOSAL);
      answerList([]);
      await render();

      const start = http.expectOne({ method: 'POST', url: START });
      expect(start.request.body).toEqual({ displayName: 'me@outlook.com', mailboxAddress: 'me@outlook.com' });
      start.flush(STARTED);
      await render();
      expect(textOf(inModal('#device-code-value'))).toBe('ABCD-EFGH');
      expect(inModal('ngb-modal-window').getAttribute('aria-labelledby')).toBe('device-code-title');

      (await ask()).flush({ accountId: 'm-1', renewed: false, mailboxVerified: true }, { status: 201, statusText: 'Created' });
      await render();
      expect(textOf(inModal('#device-code-open-links-offer'))).toContain('So that you can open mails in Outlook straight from Distill');
      await clickInModal('#device-code-later');
      answerList([MICROSOFT_ACCOUNT]);
      await render();

      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual(['"me@outlook.com" is signed in with Microsoft and added.']);
      expect(rows().map((row) => textOf(row.querySelector('.name')))).toEqual(['Outlook']);
      http.expectNone({ method: 'POST', url: '/api/source-accounts/m-1/test' });
    });

    it('starts the setup of "Open in Outlook" for the new mailbox at once with "Set up now"', async () => {
      await open([]);
      await proposeAddress(MICROSOFT_PROPOSAL);
      answerList([]);
      http.expectOne(START).flush(STARTED);
      await render();
      (await ask()).flush({ accountId: 'm-1', renewed: false, mailboxVerified: true }, { status: 201, statusText: 'Created' });
      await render();

      await clickInModal('#device-code-set-up-now');
      answerList([MICROSOFT_ACCOUNT]);
      await render();

      http.expectOne({ method: 'POST', url: '/api/microsoft-sign-ins/accounts/m-1/open-links' }).flush(STARTED);
      await render();
      expect(modalOpen()).toBe(true);
      expect(textOf(inModal('.modal-title'))).toBe('Set up opening in Outlook: me@outlook.com');
      expect(textOf(inModal('#device-code-value'))).toBe('ABCD-EFGH');
      expect(toastTexts()).toEqual(['"me@outlook.com" is signed in with Microsoft and added.']);
    });

    it('stores "Do not ask again" for the new mailbox and says so', async () => {
      await open([]);
      await proposeAddress(MICROSOFT_PROPOSAL);
      answerList([]);
      http.expectOne(START).flush(STARTED);
      await render();
      (await ask()).flush({ accountId: 'm-1', renewed: false, mailboxVerified: true }, { status: 201, statusText: 'Created' });
      await render();

      await clickInModal('#device-code-dont-ask');
      http.expectOne({ method: 'PUT', url: '/api/source-accounts/m-1/open-links-declined' }).flush(null, { status: 204, statusText: 'No Content' });
      await render();
      answerList([MICROSOFT_ACCOUNT]);
      await render();

      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual([
        '"me@outlook.com" is signed in with Microsoft and added.',
        'Distill will not ask again for "me@outlook.com". The open icon of a note now opens Outlook on the web at the inbox, not the mail.',
      ]);
    });

    it('offers "Open in Outlook" also after a sign-in whose mailbox could not be checked yet, and starts its setup', async () => {
      await open([]);
      await proposeAddress(MICROSOFT_PROPOSAL);
      answerList([]);
      http.expectOne(START).flush(STARTED);
      await render();
      (await ask()).flush({ accountId: 'm-1', renewed: false, mailboxVerified: false }, { status: 201, statusText: 'Created' });
      await render();

      expect(textOf(inModal('#device-code-open-links-offer'))).toContain('So that you can open mails in Outlook straight from Distill');
      await clickInModal('#device-code-set-up-now');
      answerList([MICROSOFT_ACCOUNT]);
      await render();

      http.expectOne({ method: 'POST', url: '/api/microsoft-sign-ins/accounts/m-1/open-links' }).flush(STARTED);
      await render();
      expect(textOf(inModal('.modal-title'))).toBe('Set up opening in Outlook: me@outlook.com');
    });

    it('tests the connection when the owner asks for it after an unchecked sign-in', async () => {
      await open([]);
      await proposeAddress(MICROSOFT_PROPOSAL);
      answerList([]);
      http.expectOne(START).flush(STARTED);
      await render();
      (await ask()).flush({ accountId: 'm-1', renewed: false, mailboxVerified: false }, { status: 201, statusText: 'Created' });
      await render();

      await clickInModal('#device-code-test-now');

      http.expectOne({ method: 'POST', url: '/api/source-accounts/m-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: 3 });
      answerList([MICROSOFT_ACCOUNT]);
      await render();
      expect(textOf(rows()[0].querySelector('[role="status"]'))).toBe('Connected. Distill can read the mailbox (3 mails in the inbox).');
    });
  });

  describe('setting up "Open in Outlook"', () => {
    const OPEN_LINKS = '/api/microsoft-sign-ins/accounts/m-1/open-links';
    const openSetup = async (): Promise<void> => {
      (rows()[0].querySelector('button.open-links-button') as HTMLButtonElement).click();
      await render();
    };

    it('starts the setup of that mailbox, names the permission, and after Microsoft confirmed shows a toast and reads the list again', async () => {
      await open([MICROSOFT_ACCOUNT]);

      await openSetup();
      http.expectOne({ method: 'POST', url: OPEN_LINKS }).flush(STARTED);
      await render();
      expect(textOf(inModal('.modal-title'))).toBe('Set up opening in Outlook: Outlook');
      expect(textOf(inModal('#device-code-open-links-intro'))).toContain('Read user basic mail');
      (await ask()).flush({ accountId: 'm-1', renewed: true, mailboxVerified: true, openLinksEnabled: true }, { status: 200, statusText: 'OK' });
      await render();
      expect(textOf(inModal('#device-code-status'))).toBe('Done. Mails of this mailbox now open in Outlook on the web.');
      await clickInModal('#device-code-close');
      answerList([{ ...MICROSOFT_ACCOUNT, mailOpenLinkState: 'Enabled' }]);
      await render();

      expect(toastTexts()).toEqual(['"Open in Outlook" is set up for "Outlook".']);
      expect(textOf(rows()[0].querySelector('.open-links-state'))).toBe('Open in Outlook: set up');
      http.expectNone({ method: 'POST', url: '/api/source-accounts/m-1/test' });
    });

    it('says that the mailbox needs a new sign-in first when the API answers 424', async () => {
      await open([MICROSOFT_ACCOUNT]);

      await openSetup();
      http.expectOne({ method: 'POST', url: OPEN_LINKS }).flush(null, { status: 424, statusText: 'Failed Dependency' });
      await render();

      expect(textOf(inModal('#device-code-status'))).toContain('first needs a new sign-in with Microsoft');
    });

    it('reads the list again and shows no success toast when the dialog is cancelled', async () => {
      await open([MICROSOFT_ACCOUNT]);

      await openSetup();
      http.expectOne({ method: 'POST', url: OPEN_LINKS }).flush(STARTED);
      await render();
      await clickInModal('#device-code-close');
      answerList([MICROSOFT_ACCOUNT]);
      await render();

      expect(toastTexts()).toEqual([]);
    });
  });

  describe('adding a Mastodon account', () => {
    const MASTODON_ACCOUNT = account({ id: 'm-9', displayName: 'Anna privat', host: 'mastodon.example', userName: 'anna@mastodon.example', authKind: 'MastodonToken', kind: 'Mastodon' });
    const MASTODON_TOKEN = 'AbCdEf0123456789secretToken';
    const openMastodon = async (): Promise<void> => {
      await openKindChoice();
      await clickInModal('#account-kind-mastodon');
      await nextFrame();
      await render();
    };
    const toConnect = async (): Promise<void> => {
      await clickInModal('#mastodon-add-next');
      await clickInModal('#mastodon-add-next');
    };

    it('offers Mastodon as a kind, and opens its dialog labelled by its title, with the first step', async () => {
      await open([]);

      await openMastodon();

      expect(inModal('ngb-modal-window').getAttribute('aria-labelledby')).toBe('mastodon-add-title');
      expect(textOf(inModal('.modal-title'))).toBe('Connect Mastodon');
      expect(textOf(inModal('.step-count'))).toBe('Step 1 of 3');
      http.expectNone({ method: 'POST', url: '/api/mastodon-accounts' });
    });

    it('connects the account, says so in a toast with the name and reads the list again; the key never stays in the page', async () => {
      await open([]);
      await openMastodon();
      await toConnect();

      await typeInModal('#mastodon-add-instance', 'mastodon.example');
      await typeInModal('#mastodon-add-name', 'Anna privat');
      await typeInModal('#mastodon-add-token', MASTODON_TOKEN);
      await clickInModal('#mastodon-add-save');
      const create = http.expectOne({ method: 'POST', url: '/api/mastodon-accounts' });
      expect(create.request.body).toEqual({
        instance: 'mastodon.example',
        accessToken: MASTODON_TOKEN,
        displayName: 'Anna privat',
        processingMode: 'Distill',
        notifyPreviewEnabled: true,
        includeBotMessages: true,
      });
      create.flush({ accountId: 'm-9', instanceHost: 'mastodon.example', acct: 'anna@mastodon.example', scopesProven: false }, { status: 201, statusText: 'Created' });
      answerList([MASTODON_ACCOUNT]);
      await render();

      expect(textOf(inModal('.result-ok'))).toBe('Connected: anna@mastodon.example at mastodon.example.');
      expect(textOf(inModal('.done-scopes-unproven'))).toContain('cannot prove that this key may only read');
      await clickInModal('#mastodon-add-finish');
      answerList([MASTODON_ACCOUNT]);
      await render();

      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual(['"Anna privat" is connected to Mastodon.']);
      expect(rows().map((row) => textOf(row.querySelector('.name')))).toEqual(['Anna privat']);
      expect(document.body.innerHTML).not.toContain(MASTODON_TOKEN);
    });

    it('sends nothing for an instance that the rule refuses, and closes on cancel without a toast', async () => {
      await open([]);
      await openMastodon();
      await toConnect();

      await typeInModal('#mastodon-add-instance', 'http://192.168.1.10');
      await typeInModal('#mastodon-add-token', MASTODON_TOKEN);
      await clickInModal('#mastodon-add-save');

      http.expectNone({ method: 'POST', url: '/api/mastodon-accounts' });
      expect(textOf(inModal('#mastodon-add-error'))).toContain('Only an https address is possible.');
      await clickInModal('#mastodon-add-cancel');
      answerList([]);
      await render();

      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual([]);
    });
  });

  describe('signing a Microsoft mailbox in again', () => {
    const openRenew = async (): Promise<void> => {
      (rows()[0].querySelector('button.sign-in-button') as HTMLButtonElement).click();
      await render();
    };

    it('starts a renewal of that mailbox and says "signed in again" when Microsoft confirmed', async () => {
      await open([account({ ...MICROSOFT_ACCOUNT, needsSignIn: true })]);

      await openRenew();
      http.expectOne({ method: 'POST', url: '/api/microsoft-sign-ins/accounts/m-1' }).flush(STARTED);
      await render();
      expect(textOf(inModal('.modal-title'))).toBe('Sign in with Microsoft: Outlook');
      (await ask()).flush({ accountId: 'm-1', renewed: true, mailboxVerified: true }, { status: 200, statusText: 'OK' });
      await render();
      await clickInModal('#device-code-close');
      answerList([MICROSOFT_ACCOUNT]);
      await render();

      expect(toastTexts()).toEqual(['"Outlook" is signed in with Microsoft again.']);
      expect(textOf(rows()[0].querySelector('.state'))).toBe('OK');
    });

    it('hands the result over also when Esc closes the dialog after Microsoft confirmed', async () => {
      await open([MICROSOFT_ACCOUNT]);
      await openRenew();
      http.expectOne('/api/microsoft-sign-ins/accounts/m-1').flush(STARTED);
      await render();
      (await ask()).flush({ accountId: 'm-1', renewed: true, mailboxVerified: true }, { status: 200, statusText: 'OK' });
      await render();

      await pressEscape();
      answerList([MICROSOFT_ACCOUNT]);
      await render();

      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual(['"Outlook" is signed in with Microsoft again.']);
    });

    it('closes with Esc while it waits, abandons the sign-in and reads the list again', async () => {
      await open([MICROSOFT_ACCOUNT]);
      await openRenew();
      http.expectOne('/api/microsoft-sign-ins/accounts/m-1').flush(STARTED);
      await render();

      await pressEscape();
      answerList([MICROSOFT_ACCOUNT]);
      await render();

      expect(modalOpen()).toBe(false);
      expect(wait.pendingCount).toBe(0);
    });

    it('does not close with Esc while a question is open, and closes once it is answered', async () => {
      await open([MICROSOFT_ACCOUNT]);
      await openRenew();
      http.expectOne('/api/microsoft-sign-ins/accounts/m-1').flush(STARTED);
      await render();
      const question = await ask();

      await pressEscape();
      expect(modalOpen()).toBe(true);
      expect(textOf(inModal('#device-code-status'))).toBe('Ending the sign-in …');

      question.flush(null, { status: 202, statusText: 'Accepted' });
      await render();
      answerList([MICROSOFT_ACCOUNT]);
      await render();
      expect(modalOpen()).toBe(false);
      expect(wait.pendingCount).toBe(0);
    });

    it('is closed when the session ends while it asks (401)', async () => {
      await open([MICROSOFT_ACCOUNT], true);
      await openRenew();
      http.expectOne('/api/microsoft-sign-ins/accounts/m-1').flush(STARTED);
      await render();

      (await ask()).flush(null, { status: 401, statusText: 'Unauthorized' });
      await render();

      expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
      expect(modalOpen()).toBe(false);
      expect(wait.pendingCount).toBe(0);
    });
  });

  describe('choosing what to add', () => {
    it('asks first what to add, labelled by its title, with a mailbox and Slack', async () => {
      await open();

      await openKindChoice();

      expect(inModal('ngb-modal-window').getAttribute('aria-labelledby')).toBe('account-kind-title');
      expect(textOf(inModal('#account-kind-mail'))).toBe('Mailbox (e-mail)');
      expect(textOf(inModal('#account-kind-slack'))).toBe('Slack');
    });

    it('adds nothing when the choice is cancelled', async () => {
      await open();
      await openKindChoice();

      await clickInModal('#account-kind-cancel');
      await nextFrame();
      await render();

      expect(modalOpen()).toBe(false);
      http.expectNone({ method: 'GET', url: MANIFEST });
      http.expectNone({ method: 'POST', url: PROPOSAL });
    });

    it('opens the Slack dialog for Slack, labelled by its title, which reads the text for Slack', async () => {
      await open();

      await openSlack();

      expect(document.body.querySelectorAll('ngb-modal-window').length).toBe(1);
      expect(textOf(inModal('.modal-title'))).toBe('Connect Slack');
      expect(inModal('ngb-modal-window').getAttribute('aria-labelledby')).toBe('slack-add-title');
      http.expectOne({ method: 'GET', url: MANIFEST }).flush('display_information: {}');
      await render();
    });

    it('gives the focus back to the add button when the Slack dialog is cancelled', async () => {
      await open();
      await openSlack();
      http.expectOne({ method: 'GET', url: MANIFEST }).flush('display_information: {}');
      await render();

      await clickInModal('#slack-add-cancel');
      await nextFrame();
      answerList([account()]);
      await render();

      expect(modalOpen()).toBe(false);
      expect(document.activeElement).toBe(host.querySelector('button.add-mailbox'));
    });

    it('connects a Slack account, says so in a toast with its name and shows it in the list', async () => {
      const slackAccount = account({ id: 's-1', displayName: 'Team Muster', host: 'team.slack.com', userName: 'anna', folder: '', authKind: 'SlackUserToken', kind: 'Slack' });
      await open([]);
      await openSlack();
      await toSlackKeyStep();
      await typeInModal('#slack-add-token', SLACK_TOKEN);

      await clickInModal('#slack-add-save');
      http.expectOne({ method: 'POST', url: SLACK_CREATE }).flush(SLACK_CREATED, { status: 201, statusText: 'Created' });
      answerList([slackAccount]);
      await render();
      await clickInModal('#slack-add-finish');
      await nextFrame();
      answerList([slackAccount]);
      await render();

      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual(['"Team Muster" is connected.']);
      expect(rows().map((row) => textOf(row.querySelector('.name')))).toEqual(['Team Muster']);
      expect(document.body.innerHTML).not.toContain(SLACK_TOKEN);
    });

    it('still says that the account is connected when Esc closes the last screen', async () => {
      await open([]);
      await openSlack();
      await toSlackKeyStep();
      await typeInModal('#slack-add-token', SLACK_TOKEN);
      await clickInModal('#slack-add-save');
      http.expectOne({ method: 'POST', url: SLACK_CREATE }).flush({ ...SLACK_CREATED, workspaceName: '' }, { status: 201, statusText: 'Created' });
      answerList([]);
      await render();

      await pressEscape();
      answerList([]);
      await render();

      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual(['"team.slack.com" is connected.']);
    });

    it('does not close with Esc while the key is checked', async () => {
      await open([]);
      await openSlack();
      await toSlackKeyStep();
      await typeInModal('#slack-add-token', SLACK_TOKEN);
      await clickInModal('#slack-add-save');

      await pressEscape();
      expect(modalOpen()).toBe(true);

      http.expectOne({ method: 'POST', url: SLACK_CREATE }).flush(null, { status: 424, statusText: 'Failed Dependency' });
      await render();
      await pressEscape();
      answerList([]);
      await render();
      expect(modalOpen()).toBe(false);
    });

    it('is closed by the session interceptor when the session ends while the key is checked (401)', async () => {
      await open([account()], true);
      await openSlack();
      await toSlackKeyStep();
      await typeInModal('#slack-add-token', SLACK_TOKEN);
      await clickInModal('#slack-add-save');

      http.expectOne({ method: 'POST', url: SLACK_CREATE }).flush(null, { status: 401, statusText: 'Unauthorized' });
      await render();

      expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual([]);
      expect(document.body.innerHTML).not.toContain(SLACK_TOKEN);
    });
  });

  describe('the session ends through another request while a Slack key is checked', () => {
    it('closes the Slack dialog, claims no success and keeps no key on the page', async () => {
      await open([account()], true);
      await openSlack();
      await toSlackKeyStep();
      await typeInModal('#slack-add-token', SLACK_TOKEN);
      await clickInModal('#slack-add-save');
      const create = http.expectOne({ method: 'POST', url: SLACK_CREATE });

      fixture.debugElement.injector.get(MailboxesPageService).load();
      http.expectOne({ method: 'GET', url: LIST }).flush(null, { status: 401, statusText: 'Unauthorized' });
      await render();
      await nextFrame();
      await render();
      expect(create.cancelled).toBe(true);
      answerList([]);
      await render();

      expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual([]);
      expect(document.body.innerHTML).not.toContain(SLACK_TOKEN);
    });
  });

  describe('leaving the page while a dialog is open (browser "back")', () => {
    const leavePage = async (): Promise<void> => {
      fixture.destroy();
      const application = TestBed.inject(ApplicationRef);
      application.tick();
      await nextFrame();
      application.tick();
      await nextFrame();
    };

    it('closes the add dialog that waits for the check of the new mailbox, so that it is no dead end', async () => {
      await open([]);
      const create = await startCreate();
      create.flush(NEW_ID);
      await render();
      expect(textOf(inModal('#mailbox-add-status'))).toBe('Checking … this can take up to 20 seconds.');
      expect(inModal('#mailbox-add-done')).toBeNull();

      await leavePage();

      expect(modalOpen()).toBe(false);
    });

    it('closes the add dialog although it is still saving, because the page that would show the result is gone', async () => {
      await open([]);
      const create = await startCreate();

      await leavePage();
      expect(modalOpen()).toBe(false);
      create.flush(NEW_ID);

      http.expectNone({ method: 'POST', url: `/api/source-accounts/${NEW_ID}/test` });
    });

    it('closes the add dialog on its first step as well, and never reads the list of the gone page again', async () => {
      await open([]);
      const page = fixture.debugElement.injector.get(MailboxesPageService);
      await openAdd();
      const load = vi.spyOn(page, 'load');

      await leavePage();

      expect(modalOpen()).toBe(false);
      expect(load).not.toHaveBeenCalled();
    });

    it('closes the sign-in by code that waits for the owner and stops asking', async () => {
      await open([]);
      await proposeAddress(MICROSOFT_PROPOSAL);
      answerList([]);
      http.expectOne(START).flush(STARTED);
      await render();
      expect(textOf(inModal('#device-code-value'))).toBe('ABCD-EFGH');

      await leavePage();

      expect(modalOpen()).toBe(false);
      expect(wait.pendingCount).toBe(0);
    });

    it('lets an open question of the sign-in by code be answered first, then closes', async () => {
      await open([]);
      await proposeAddress(MICROSOFT_PROPOSAL);
      answerList([]);
      http.expectOne(START).flush(STARTED);
      await render();
      const question = await ask();

      await leavePage();
      expect(modalOpen()).toBe(true);
      expect(textOf(inModal('#device-code-status'))).toBe('Ending the sign-in …');

      question.flush(null, { status: 202, statusText: 'Accepted' });
      await leavePage();

      expect(modalOpen()).toBe(false);
      expect(wait.pendingCount).toBe(0);
    });

    it('closes the Slack dialog too', async () => {
      await open([]);
      await openSlack();
      http.expectOne({ method: 'GET', url: MANIFEST }).flush('display_information: {}');
      await render();

      await leavePage();

      expect(modalOpen()).toBe(false);
    });

    it('closes the Slack dialog while the key is checked, and its key field is empty', async () => {
      await open([]);
      const dialog = await openSlack();
      await toSlackKeyStep();
      await typeInModal('#slack-add-token', SLACK_TOKEN);
      expect(dialog.token()).toBe(SLACK_TOKEN);
      await clickInModal('#slack-add-save');
      const create = http.expectOne({ method: 'POST', url: SLACK_CREATE });

      await leavePage();

      expect(modalOpen()).toBe(false);
      expect(dialog.token()).toBe('');
      expect(create.cancelled).toBe(true);
      expect(document.body.innerHTML).not.toContain(SLACK_TOKEN);
      expect(toastTexts()).toEqual([]);

      const nextPage = TestBed.createComponent(AccountsCardComponent);
      nextPage.detectChanges();
      http.expectOne({ method: 'GET', url: LIST }).flush([]);
      nextPage.destroy();
    });

    it('still says that the mailbox was added when Microsoft confirmed while the page was gone', async () => {
      await open([]);
      await proposeAddress(MICROSOFT_PROPOSAL);
      answerList([]);
      http.expectOne(START).flush(STARTED);
      await render();
      const question = await ask();
      await leavePage();

      question.flush({ accountId: 'm-1', renewed: false, mailboxVerified: true }, { status: 201, statusText: 'Created' });
      await leavePage();

      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual(['"me@outlook.com" is signed in with Microsoft and added.']);
      http.expectNone({ method: 'POST', url: '/api/source-accounts/m-1/test' });
    });
  });
});
