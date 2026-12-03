// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { CLOCK } from '../../../../application/polling/clock.token';
import { WAIT } from '../../../../application/polling/wait.token';
import { MisskeyAuthorisationStarted } from '../../../../domain/models/misskey/misskey-authorisation-started.interface';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { EndablePage } from '../../../../testing/endable-page.testing';
import { ManualWait } from '../../../../testing/manual-wait.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { MisskeyAddDialogComponent } from './misskey-add-dialog.component';
import { MisskeyAddRequest } from './misskey-add-request.type';

type FlushBody = Parameters<TestRequest['flush']>[0];

const START_URL = '/api/misskey-accounts/authorisations';
const RENEW_URL = '/api/misskey-accounts/acc-9/authorisations';
const POLL_URL = '/api/misskey-accounts/authorisations/a-1/poll';
const CANCEL_URL = '/api/misskey-accounts/authorisations/a-1';
const LIST_URL = '/api/source-accounts';
const NOW_MS = Date.parse('2026-12-03T10:00:00Z');
const AUTHORIZE =
  'https://misskey.example/miauth/0f1e2d3c-aaaa-4bbb-8ccc-123456789abc?name=Klacks%20Distill%20%28read-only%29&permission=read:notifications,read:chat';
const STARTED: MisskeyAuthorisationStarted = { authorisationId: 'a-1', authorizeUrl: AUTHORIZE, expiresInSeconds: 600, pollIntervalSeconds: 5 };
const CREATED = { state: 'created', accountId: 'acc-1', server: 'misskey.example', userName: 'anna' };
const RENEW: MisskeyAddRequest = { mode: 'renew', accountId: 'acc-9', displayName: 'Mein Misskey', server: 'misskey.example' };

describe('MisskeyAddDialogComponent', () => {
  let fixture: ComponentFixture<MisskeyAddDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let wait: ManualWait;
  let page: EndablePage;
  let now: number;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };

  const open = async (request: MisskeyAddRequest = { mode: 'new' }): Promise<void> => {
    wait = new ManualWait();
    page = new EndablePage();
    now = NOW_MS;
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [MisskeyAddDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: NgbActiveModal, useValue: activeModal },
        page.provider,
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => now },
        englishTranslation(),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(MisskeyAddDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentInstance.configure(request);
    await settle(fixture);
  };

  afterEach(() => http.verify({ ignoreCancelled: true }));

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const click = async (selector: string): Promise<void> => {
    el<HTMLElement>(selector).click();
    await settle(fixture);
  };
  const type = async (selector: string, value: string): Promise<void> => {
    typeInto(el<HTMLInputElement>(selector), value);
    await settle(fixture);
  };
  const statusText = (): string => textOf(el('#misskey-add-status'));
  const alertText = (): string => textOf(el('#misskey-add-error'));
  const startRequest = (): TestRequest => http.expectOne({ method: 'POST', url: START_URL });
  const connect = async (server = 'misskey.example'): Promise<void> => {
    await type('#misskey-add-server', server);
    await click('#misskey-add-save');
  };
  const reachConsent = async (): Promise<void> => {
    await connect();
    startRequest().flush(STARTED, { status: 201, statusText: 'Created' });
    await settle(fixture);
  };
  const ask = async (): Promise<TestRequest> => {
    now += 5000;
    for (let index = 0; index < 5; index += 1) wait.elapse();
    await settle(fixture);
    return http.expectOne({ method: 'POST', url: POLL_URL });
  };
  const answer = async (body: FlushBody, status = 200): Promise<void> => {
    (await ask()).flush(body, { status, statusText: 'answer' });
    await settle(fixture);
  };
  const cancelled = (): void => http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });

  describe('the form', () => {
    it('says plainly what Distill reads, that it never writes, how the token comes and what an AI gets', async () => {
      await open();

      const body = textOf(el('.modal-body'));
      expect(textOf(el('#misskey-add-title'))).toBe('Connect a Misskey server');
      expect(body).toContain('mentions, replies to your notes, quotes of your notes, direct notes and chat messages');
      expect(body).toContain('Reactions, renotes and everything else are ignored');
      expect(body).toContain('never marks a notification or a chat as read');
      expect(body).toContain('There is no field for a key, on purpose');
      expect(body).toContain('In the mode "Summarise with AI"');
      expect(body).not.toContain('Discourse');
    });

    it('has a server field no password manager takes, an optional name, both modes with the preview switch and no token field', async () => {
      await open();

      const server = el<HTMLInputElement>('#misskey-add-server');
      expect(server.type).toBe('text');
      expect(server.getAttribute('autocomplete')).toBe('off');
      expect(server.getAttribute('maxlength')).toBe('300');
      expect(el('#misskey-add-name')).not.toBeNull();
      expect(el<HTMLInputElement>('#misskey-add-distill').checked).toBe(true);
      expect(el('#misskey-add-notify-only')).not.toBeNull();
      expect(el('#misskey-add-preview')).not.toBeNull();
      expect(host.querySelector('input[type="password"]')).toBeNull();
      expect(textOf(el('#misskey-add-distill-hint'))).toContain('only the one note or chat message');
    });

    it.each([
      ['', 'Enter the address of your Misskey server.'],
      ['misskey.example:8443', 'does not accept a port'],
      ['http://misskey.example', 'Only an https address is possible'],
    ])('refuses the server %j before anything is sent', async (text, sentence) => {
      await open();

      await connect(text);

      expect(alertText()).toContain(sentence);
      expect(el('#misskey-add-server').getAttribute('aria-invalid')).toBe('true');
      http.expectNone(START_URL);
    });

    it('sends the server, the name, the mode and the preview switch, and freezes the fields while the start is asked', async () => {
      await open();
      await type('#misskey-add-name', ' Mein Misskey ');
      await click('#misskey-add-notify-only');

      await connect(' https://misskey.example/ ');

      const request = startRequest();
      expect(request.request.body).toEqual({
        server: 'https://misskey.example/',
        displayName: 'Mein Misskey',
        processingMode: 'NotifyOnly',
        notifyPreviewEnabled: true,
      });
      expect(statusText()).toBe('Distill is asking your server … this can take a few seconds.');
      expect(el<HTMLInputElement>('#misskey-add-server').disabled).toBe(true);
      request.flush(STARTED, { status: 201, statusText: 'Created' });
      await settle(fixture);
    });

    it.each([
      ['notMisskey', 'does not seem to belong to a Misskey server'],
      ['tooOld', 'older than 13.14.0'],
    ])('names the reason %s of a refused start and keeps the form', async (reason, sentence) => {
      await open();
      await connect();

      startRequest().flush({ reason }, { status: 424, statusText: 'Failed Dependency' });
      await settle(fixture);

      expect(alertText()).toContain(sentence);
      expect(el<HTMLInputElement>('#misskey-add-server').disabled).toBe(false);
      await type('#misskey-add-server', 'other.example');
      expect(alertText()).toBe('');
    });

    it('dismisses on cancel and sends nothing', async () => {
      await open();

      await click('#misskey-add-cancel');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectNone(START_URL);
    });
  });

  describe('the consent step', () => {
    it('opens the consent page from an icon with a tooltip in a new tab, shows the address nowhere else, and keeps the time outside the live region', async () => {
      await open();
      await reachConsent();

      const link = el<HTMLAnchorElement>('#misskey-add-link');
      expect(link.getAttribute('href')).toBe(new URL(AUTHORIZE).href);
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.getAttribute('title')).toBe('Confirm on your server');
      expect(link.getAttribute('aria-label')).toBe('Open the consent page of "misskey.example" (new tab)');
      expect(textOf(link)).toBe('');
      expect(textOf(el('.modal-body'))).not.toContain('miauth');
      expect(textOf(el('.modal-body'))).toContain('exactly two permissions');
      expect(textOf(el('#misskey-add-valid-for'))).toBe('The confirmation is still possible for 10:00 (minutes:seconds).');
      expect(el('#misskey-add-status').contains(el('#misskey-add-valid-for'))).toBe(false);
      expect(statusText()).toContain('Waiting for your confirmation on the server');
      expect(el('#misskey-add-status').getAttribute('aria-live')).toBe('polite');
      expect(document.activeElement).toBe(el('#misskey-add-heading'));
    });

    it('shows no link and no address when the API answers a consent link that is not the server own one, and gives the place back', async () => {
      await open();
      await connect();

      startRequest().flush({ ...STARTED, authorizeUrl: AUTHORIZE.replace('misskey.example', 'evil.example') }, { status: 201, statusText: 'Created' });
      await settle(fixture);
      cancelled();

      expect(el('#misskey-add-link')).toBeNull();
      expect(textOf(el('.modal-body'))).not.toContain('evil.example');
      expect(alertText()).toContain('could not be started properly');
    });
  });

  describe('the answer', () => {
    it('closes with the account when the server confirmed, after showing what is connected', async () => {
      await open();
      await type('#misskey-add-name', 'Mein Misskey');
      await reachConsent();

      await answer(CREATED);

      expect(textOf(el('#misskey-add-heading'))).toBe('Connected');
      expect(textOf(el('.modal-body'))).toContain('Connected at misskey.example as:');
      expect(el('#misskey-add-done-user')?.tagName).toBe('STRONG');
      expect(textOf(el('#misskey-add-done-user'))).toBe('anna');
      expect(textOf(el('.modal-body'))).toContain('Not your account? Delete it here again right away and revoke the app on your server.');
      expect(textOf(el('.modal-body'))).toContain('Distill summarises the messages of this account with AI.');
      expect(textOf(el('.modal-body'))).toContain('Klacks Distill (read-only)');
      expect(el('#misskey-add-link')).toBeNull();
      http.match({ method: 'GET', url: LIST_URL }).forEach((request) => request.flush([]));

      await click('#misskey-add-finish');

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-1', displayName: 'Mein Misskey', renewed: false });
      http.expectNone(CANCEL_URL);
    });

    it.each([
      ['expired', 'ran out or you refused', true],
      ['wrongAccount', 'a different account than the one Distill already knows', true],
      ['missingPermission', 'did not grant the permission to read notifications', true],
      ['failed', 'Connecting did not work', true],
      ['alreadyExists', 'already has this account on this server', false],
    ])('says in plain words what %s means and offers a restart only where it can help', async (state, sentence, restartable) => {
      await open();
      await reachConsent();

      await answer({ state });

      expect(statusText()).toContain(sentence);
      expect(el('#misskey-add-restart') !== null).toBe(restartable);
      expect(el('#misskey-add-link')).toBeNull();
      expect(textOf(el('#misskey-add-close'))).toBe('Close');
    });

    it('starts again from the restart icon and keeps the consent step while it asks', async () => {
      await open();
      await reachConsent();
      await answer({ state: 'expired' });

      expect(el('#misskey-add-restart').getAttribute('aria-label')).toBe('Start again');
      await click('#misskey-add-restart');

      expect(el('#misskey-add-server')).toBeNull();
      const request = startRequest();
      expect(request.request.body).toMatchObject({ server: 'misskey.example' });
      request.flush({ ...STARTED, authorisationId: 'a-1' }, { status: 201, statusText: 'Created' });
      await settle(fixture);
      expect(el('#misskey-add-link')).not.toBeNull();
    });

    it('says that the server slows the questions down', async () => {
      await open();
      await reachConsent();

      await answer({ state: 'rateLimited', retryAfterSeconds: 20 });

      expect(statusText()).toContain('Your server is slowing down requests right now');
      expect(el('#misskey-add-link')).not.toBeNull();
    });

    it('says that Distill is not reachable after three failures in a row and offers the retry icon', async () => {
      await open();
      await reachConsent();

      for (let index = 0; index < 3; index += 1) {
        (await ask()).error(new ProgressEvent('error'));
        await settle(fixture);
      }

      expect(statusText()).toContain('Distill cannot be reached right now');
      expect(el('#misskey-add-retry').getAttribute('aria-label')).toBe('Check again');
      await click('#misskey-add-retry');
      expect(statusText()).toContain('Waiting for your confirmation on the server');
    });

    it('ends by itself when the session has ended (401)', async () => {
      await open();
      await reachConsent();

      await answer(null, 401);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    });
  });

  describe('closing', () => {
    it('abandons a waiting attempt and tells the API', async () => {
      await open();
      await reachConsent();

      await click('#misskey-add-close');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      cancelled();
    });

    it('waits for the answer of an open question and then closes with the account that was just connected', async () => {
      await open();
      await reachConsent();
      const question = await ask();

      await click('#misskey-add-close');

      expect(activeModal.dismiss).not.toHaveBeenCalled();
      expect(statusText()).toBe('Ending the connection …');
      expect(fixture.componentInstance.allowDismiss()).toBe(false);

      question.flush(CREATED);
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-1', displayName: 'misskey.example', renewed: false });
      http.match({ method: 'GET', url: LIST_URL }).forEach((request) => request.flush([]));
    });

    it('closes by itself and abandons the attempt when the page behind the dialog ends', async () => {
      await open();
      await reachConsent();

      page.end();
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      cancelled();
    });
  });

  describe('connecting a stored account again', () => {
    it('goes straight to the consent step with the name in the title, checked against the stored server', async () => {
      await open(RENEW);

      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED, { status: 201, statusText: 'Created' });
      await settle(fixture);

      expect(textOf(el('#misskey-add-title'))).toBe('Connect again: "Mein Misskey"');
      expect(el('#misskey-add-server')).toBeNull();
      expect(el('#misskey-add-link')?.getAttribute('href')).toBe(new URL(AUTHORIZE).href);
    });

    it('closes with the renewal and says that the old access stays on the server until it is removed there', async () => {
      await open(RENEW);
      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED, { status: 201, statusText: 'Created' });
      await settle(fixture);

      await answer({ state: 'renewed', accountId: 'acc-9' });

      expect(textOf(el('.modal-body'))).toContain('The account at misskey.example is connected again.');
      expect(textOf(el('.modal-body'))).toContain('The old access stays on your server');
      http.match({ method: 'GET', url: LIST_URL }).forEach((request) => request.flush([]));
      await click('#misskey-add-finish');
      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-9', displayName: 'Mein Misskey', renewed: true });
    });

    it('says that the account is gone when the API no longer knows it, without a restart', async () => {
      await open(RENEW);

      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(null, { status: 404, statusText: 'Not Found' });
      await settle(fixture);

      expect(alertText()).toContain('This account no longer exists in Distill');
      expect(el('#misskey-add-restart')).toBeNull();
    });

    it('names the 409 of a renewal for both of its causes and offers to start it again', async () => {
      await open(RENEW);

      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(alertText()).toContain('is not a Misskey account, or three connections with servers are already waiting');
      expect(el('#misskey-add-restart')).not.toBeNull();
    });
  });
});
