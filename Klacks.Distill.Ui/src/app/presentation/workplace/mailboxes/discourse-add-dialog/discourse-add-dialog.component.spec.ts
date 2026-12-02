// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { CLOCK } from '../../../../application/polling/clock.token';
import { WAIT } from '../../../../application/polling/wait.token';
import { DiscourseAuthorisationStarted } from '../../../../domain/models/discourse/discourse-authorisation-started.interface';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { EndablePage } from '../../../../testing/endable-page.testing';
import { ManualWait } from '../../../../testing/manual-wait.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { DiscourseAddDialogComponent } from './discourse-add-dialog.component';
import { DiscourseAddRequest } from './discourse-add-request.type';

type FlushBody = Parameters<TestRequest['flush']>[0];

const START_URL = '/api/discourse-accounts/authorisations';
const RENEW_URL = '/api/discourse-accounts/acc-9/authorisations';
const POLL_URL = '/api/discourse-accounts/authorisations/a-1/poll';
const CANCEL_URL = '/api/discourse-accounts/authorisations/a-1';
const LIST_URL = '/api/source-accounts';
const NOW_MS = Date.parse('2026-12-02T10:00:00Z');
const ACTIVATION = 'https://forum.example/user-api-key/activate?request=Ab3-_9Zx';
const STARTED: DiscourseAuthorisationStarted = {
  authorisationId: 'a-1',
  userCode: 'ABCD-EFGH',
  activationUrl: ACTIVATION,
  expiresInSeconds: 600,
  pollIntervalSeconds: 5,
};
const CREATED = { state: 'created', accountId: 'acc-1', forum: 'forum.example', userName: 'anna' };
const RENEW: DiscourseAddRequest = { mode: 'renew', accountId: 'acc-9', displayName: 'Mein Forum', forum: 'forum.example' };

describe('DiscourseAddDialogComponent', () => {
  let fixture: ComponentFixture<DiscourseAddDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let wait: ManualWait;
  let page: EndablePage;
  let now: number;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };

  const open = async (request: DiscourseAddRequest = { mode: 'new' }): Promise<void> => {
    wait = new ManualWait();
    page = new EndablePage();
    now = NOW_MS;
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [DiscourseAddDialogComponent],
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
    fixture = TestBed.createComponent(DiscourseAddDialogComponent);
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
  const statusText = (): string => textOf(el('#discourse-add-status'));
  const alertText = (): string => textOf(el('#discourse-add-error'));
  const startRequest = (): TestRequest => http.expectOne({ method: 'POST', url: START_URL });
  const connect = async (forum = 'forum.example'): Promise<void> => {
    await type('#discourse-add-forum', forum);
    await click('#discourse-add-save');
  };
  const reachCode = async (): Promise<void> => {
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
  const withClipboard = async (clipboard: unknown, body: () => Promise<void>): Promise<void> => {
    Object.defineProperty(navigator, 'clipboard', { value: clipboard, configurable: true });
    try {
      await body();
    } finally {
      Reflect.deleteProperty(navigator, 'clipboard');
    }
  };
  const flushPromises = async (): Promise<void> => {
    await Promise.resolve();
    await settle(fixture);
  };

  describe('the form', () => {
    it('says plainly what Distill reads, that it never writes, how the key comes and what an AI gets', async () => {
      await open();

      const body = textOf(el('.modal-body'));
      expect(textOf(el('#discourse-add-title'))).toBe('Connect a Discourse forum');
      expect(body).toContain('only what is addressed to you: mentions, replies to your posts, quotes of your posts and private messages');
      expect(body).toContain('Likes and everything else are ignored');
      expect(body).toContain('never writes, replies, likes, flags or deletes anything in your forum');
      expect(body).toContain('You copy no key');
      expect(body).toContain('only the right to read');
      expect(body).toContain('In the mode "Summarise with AI" the text of each post goes to your AI provider');
      expect(body).not.toContain('Slack');
      expect(body).not.toContain('Mastodon');
    });

    it('has a forum field no password manager takes, an optional name, both modes with the preview switch and no bot switch', async () => {
      await open();

      const forum = el<HTMLInputElement>('#discourse-add-forum');
      expect(forum.value).toBe('');
      expect(forum.type).toBe('text');
      expect(forum.getAttribute('autocomplete')).toBe('off');
      expect(forum.getAttribute('maxlength')).toBe('300');
      expect(el<HTMLInputElement>('#discourse-add-name').getAttribute('maxlength')).not.toBeNull();
      expect(el<HTMLInputElement>('#discourse-add-distill').checked).toBe(true);
      expect(el('#discourse-add-notify-only')).not.toBeNull();
      expect(el('#discourse-add-preview')).not.toBeNull();
      expect(el('#discourse-add-bot-messages')).toBeNull();
      expect(textOf(el('#discourse-add-distill-hint'))).toContain('gets only the one post, without earlier ones');
      expect(el('#discourse-add-save').getAttribute('type')).toBe('submit');
    });

    it.each([
      ['', 'Enter the address of your Discourse forum.'],
      ['forum.example/community', 'Enter only the name of the forum'],
      ['forum.example:8443', 'does not accept a port'],
      ['192.168.0.1', 'does not accept a numeric address'],
      ['forum', 'A name of one word'],
      ['http://forum.example', 'Only an https address is possible'],
    ])('refuses the forum %j before anything is sent', async (text, sentence) => {
      await open();

      await connect(text);

      expect(alertText()).toContain(sentence);
      expect(el('#discourse-add-forum').getAttribute('aria-invalid')).toBe('true');
      http.expectNone(START_URL);
    });

    it('sends the forum, the name, the mode and the preview switch, and freezes the fields while the start is asked', async () => {
      await open();
      await type('#discourse-add-name', ' Mein Forum ');
      await click('#discourse-add-notify-only');

      await connect(' https://forum.example/ ');

      const request = startRequest();
      expect(request.request.body).toEqual({
        forum: 'https://forum.example/',
        displayName: 'Mein Forum',
        processingMode: 'NotifyOnly',
        notifyPreviewEnabled: true,
      });
      expect(statusText()).toBe('Distill is asking your forum … this can take a few seconds.');
      expect(el<HTMLInputElement>('#discourse-add-forum').disabled).toBe(true);
      expect(el<HTMLButtonElement>('#discourse-add-save').disabled).toBe(true);
      request.flush(STARTED, { status: 201, statusText: 'Created' });
    });

    it('names a refused start, keeps the form and clears the sentence when the owner types again', async () => {
      await open();
      await connect();

      startRequest().flush({ reason: 'noDeviceCode' }, { status: 424, statusText: 'Failed Dependency' });
      await settle(fixture);

      expect(alertText()).toContain('does not offer connecting with a code');
      expect(el('#discourse-add-forum')).not.toBeNull();
      expect(el<HTMLInputElement>('#discourse-add-forum').disabled).toBe(false);

      await type('#discourse-add-forum', 'other.example');

      expect(alertText()).toBe('');
    });

    it('says how long to wait when the forum slows the start down', async () => {
      await open();
      await connect();

      startRequest().flush(null, { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '90' } });
      await settle(fixture);

      expect(alertText()).toMatch(/Try again in .+minute/);
    });

    it('dismisses on cancel and sends nothing', async () => {
      await open();

      await click('#discourse-add-cancel');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectNone(START_URL);
    });
  });

  describe('the code', () => {
    it('shows the code as plain text, the link as an icon with a tooltip, and the time outside the live region', async () => {
      await open();
      await reachCode();

      expect(textOf(el('#discourse-add-code'))).toBe('ABCD-EFGH');
      expect(el('#discourse-add-code').hasAttribute('aria-label')).toBe(false);
      expect(textOf(el('#discourse-add-code').previousElementSibling as HTMLElement)).toBe('Code:');
      const link = el<HTMLAnchorElement>('#discourse-add-link');
      expect(link.getAttribute('href')).toBe(ACTIVATION);
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.getAttribute('title')).toBe('Confirm in the forum');
      expect(link.getAttribute('aria-label')).toBe('Open the confirmation page of "forum.example" (new tab)');
      expect(textOf(link)).toBe('');
      expect(textOf(el('#discourse-add-valid-for'))).toBe('The code is still valid for 10:00 (minutes:seconds).');
      expect(el('#discourse-add-status').contains(el('#discourse-add-valid-for'))).toBe(false);
      expect(statusText()).toBe('Waiting for your confirmation in the forum …');
      expect(el('#discourse-add-status').getAttribute('aria-live')).toBe('polite');
      expect(el('#discourse-add-status').getAttribute('role')).toBe('status');
    });

    it('counts the time down', async () => {
      await open();
      await reachCode();

      now += 5000;
      for (let index = 0; index < 5; index += 1) wait.elapse();
      await settle(fixture);
      http.expectOne({ method: 'POST', url: POLL_URL }).flush({ state: 'pending' });
      await settle(fixture);

      expect(textOf(el('#discourse-add-valid-for'))).toBe('The code is still valid for 9:55 (minutes:seconds).');
    });

    it('shows an address that is not the link of the forum as plain text with a warning, never as a link', async () => {
      await open();
      await connect();

      startRequest().flush({ ...STARTED, activationUrl: 'https://evil.example/user-api-key/activate' }, { status: 201, statusText: 'Created' });
      await settle(fixture);

      expect(el('#discourse-add-link')).toBeNull();
      expect(el('.uri-text').textContent).toBe('https://evil.example/user-api-key/activate');
      expect(textOf(el('.link-warning'))).toContain('does not belong to the confirmation page of your forum');
    });

    it('moves the focus to the heading of the step', async () => {
      await open();
      await reachCode();

      expect(document.activeElement).toBe(el('#discourse-add-heading'));
    });

    it('has copy as an icon that says "Copied" afterwards', async () => {
      await open();
      await reachCode();
      const writeText = vi.fn().mockResolvedValue(undefined);

      await withClipboard({ writeText }, async () => {
        expect(el('#discourse-add-copy').getAttribute('aria-label')).toBe('Copy code');
        await click('#discourse-add-copy');
        await flushPromises();

        expect(writeText).toHaveBeenCalledWith('ABCD-EFGH');
        expect(el('#discourse-add-copy').getAttribute('aria-label')).toBe('Copied');
        expect(textOf(el('#discourse-add-copy'))).toBe('');
      });
    });

    it('says how to copy by hand when the clipboard refuses, and never says "Copied"', async () => {
      await open();
      await reachCode();

      await withClipboard({ writeText: vi.fn().mockRejectedValue(new Error('denied')) }, async () => {
        await click('#discourse-add-copy');
        await flushPromises();

        expect(el('#discourse-add-copy').getAttribute('aria-label')).toBe('Copy code');
        expect(textOf(el('.copy-failed'))).toContain('copy it by hand');
      });
    });

    it('says how to copy by hand when there is no clipboard', async () => {
      await open();
      await reachCode();

      await click('#discourse-add-copy');

      expect(textOf(el('.copy-failed'))).toContain('copy it by hand');
    });
  });

  describe('the answer', () => {
    it('closes with the account when the forum confirmed, after showing what is connected', async () => {
      await open();
      await type('#discourse-add-name', 'Mein Forum');
      await reachCode();

      await answer(CREATED);

      expect(textOf(el('#discourse-add-heading'))).toBe('Connected');
      expect(textOf(el('.modal-body'))).toContain('Connected: anna at forum.example.');
      expect(textOf(el('.modal-body'))).toContain('Distill summarises the messages of this account with AI.');
      expect(textOf(el('.modal-body'))).toContain('at most 20 messages');
      expect(textOf(el('.modal-body'))).toContain('revoke it');
      http.match({ method: 'GET', url: LIST_URL }).forEach((request) => request.flush([]));

      await click('#discourse-add-finish');

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-1', displayName: 'Mein Forum', renewed: false });
      http.expectNone(CANCEL_URL);
    });

    it('takes the forum address for the toast when no name was typed', async () => {
      await open();
      await reachCode();
      await answer(CREATED);
      http.match({ method: 'GET', url: LIST_URL }).forEach((request) => request.flush([]));

      await click('#discourse-add-finish');

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-1', displayName: 'forum.example', renewed: false });
    });

    it.each([
      ['denied', 'You declined connecting in the forum', true],
      ['expired', 'The code has expired', true],
      ['wrongAccount', 'a different account than the one Distill already knows', true],
      ['failed', 'Connecting did not work', true],
      ['alreadyExists', 'already has this account in this forum', false],
      ['scopeNotAllowed', 'allows no key that may only read', false],
    ])('says in plain words what %s means, and offers a restart only where a restart can help', async (state, sentence, restartable) => {
      await open();
      await reachCode();

      await answer({ state });

      expect(statusText()).toContain(sentence);
      expect(el('#discourse-add-restart') !== null).toBe(restartable);
      expect(el('#discourse-add-code')).toBeNull();
      expect(textOf(el('#discourse-add-close'))).toBe('Close');
    });

    it('starts again from the restart icon with the same request', async () => {
      await open();
      await reachCode();
      await answer({ state: 'expired' });

      expect(el('#discourse-add-restart').getAttribute('aria-label')).toBe('Start again');
      await click('#discourse-add-restart');

      const request = startRequest();
      expect(request.request.body).toMatchObject({ forum: 'forum.example' });
      request.flush({ ...STARTED, userCode: 'WXYZ-2345' }, { status: 201, statusText: 'Created' });
      await settle(fixture);
      expect(textOf(el('#discourse-add-code'))).toBe('WXYZ-2345');
    });

    it('keeps showing the code step while a restart asks again, never the frozen form', async () => {
      await open();
      await reachCode();
      await answer({ state: 'expired' });

      await click('#discourse-add-restart');

      expect(el('#discourse-add-forum')).toBeNull();
      expect(el('#discourse-add-heading')).not.toBeNull();
      expect(statusText()).toBe('Distill is asking your forum … this can take a few seconds.');
      startRequest().flush({ ...STARTED, userCode: 'WXYZ-2345' }, { status: 201, statusText: 'Created' });
    });

    it('says that the forum slows the questions down and keeps the code', async () => {
      await open();
      await reachCode();

      await answer({ state: 'rateLimited', retryAfterSeconds: 20 });

      expect(statusText()).toBe('Your forum is slowing down requests right now; Distill asks a little less often …');
      expect(textOf(el('#discourse-add-code'))).toBe('ABCD-EFGH');
    });

    it('ends by itself when the session has ended (401), without a sentence', async () => {
      await open();
      await reachCode();

      await answer(null, 401);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    });

    it('says that Distill is not reachable after three failures in a row and offers the retry icon', async () => {
      await open();
      await reachCode();

      for (let index = 0; index < 3; index += 1) {
        (await ask()).error(new ProgressEvent('error'));
        await settle(fixture);
      }

      expect(statusText()).toContain('Distill cannot be reached right now');
      expect(el('#discourse-add-retry').getAttribute('aria-label')).toBe('Check again');
      expect(textOf(el('#discourse-add-retry'))).toBe('');
      expect(textOf(el('#discourse-add-code'))).toBe('ABCD-EFGH');

      await click('#discourse-add-retry');

      expect(statusText()).toBe('Waiting for your confirmation in the forum …');
    });
  });

  describe('closing', () => {
    it('abandons a waiting attempt and tells the API', async () => {
      await open();
      await reachCode();

      await click('#discourse-add-close');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
    });

    it('lets Esc and the backdrop close a waiting dialog, the same way', async () => {
      await open();
      await reachCode();

      expect(fixture.componentInstance.allowDismiss()).toBe(true);
    });

    it('waits for the answer of an open question and then closes with the account that was just connected', async () => {
      await open();
      await reachCode();
      const question = await ask();

      await click('#discourse-add-close');

      expect(activeModal.dismiss).not.toHaveBeenCalled();
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(statusText()).toBe('Ending the connection …');
      expect(fixture.componentInstance.allowDismiss()).toBe(false);

      question.flush(CREATED);
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-1', displayName: 'forum.example', renewed: false });
      http.match({ method: 'GET', url: LIST_URL }).forEach((request) => request.flush([]));
    });

    it('abandons the attempt when the question that was open says "pending"', async () => {
      await open();
      await reachCode();
      const question = await ask();
      await click('#discourse-add-close');

      question.flush({ state: 'pending' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
    });

    it('waits for the start that is still being asked, then abandons the attempt it got', async () => {
      await open();
      await connect();
      await click('#discourse-add-cancel');

      expect(activeModal.dismiss).not.toHaveBeenCalled();

      startRequest().flush(STARTED, { status: 201, statusText: 'Created' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
    });

    it('closes by itself and abandons the attempt when the page behind the dialog ends', async () => {
      await open();
      await reachCode();

      page.end();
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectOne({ method: 'DELETE', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
    });
  });

  describe('connecting a stored account again', () => {
    it('goes straight to the code with the name in the title, without the form', async () => {
      await open(RENEW);

      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED, { status: 201, statusText: 'Created' });
      await settle(fixture);

      expect(textOf(el('#discourse-add-title'))).toBe('Connect again: "Mein Forum"');
      expect(el('#discourse-add-forum')).toBeNull();
      expect(textOf(el('#discourse-add-code'))).toBe('ABCD-EFGH');
      expect(el('#discourse-add-link')?.getAttribute('href')).toBe(ACTIVATION);
    });

    it('closes with the renewal and says it is connected again', async () => {
      await open(RENEW);
      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED, { status: 201, statusText: 'Created' });
      await settle(fixture);

      await answer({ state: 'renewed', accountId: 'acc-9' });

      expect(textOf(el('.modal-body'))).toContain('The account at forum.example is connected again.');
      http.match({ method: 'GET', url: LIST_URL }).forEach((request) => request.flush([]));
      await click('#discourse-add-finish');
      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-9', displayName: 'Mein Forum', renewed: true });
    });

    it('names a renewal that is refused and offers to start it again', async () => {
      await open(RENEW);

      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(null, { status: 502, statusText: 'Bad Gateway' });
      await settle(fixture);

      expect(alertText()).toContain('Your forum was not reachable');
      expect(el('#discourse-add-forum')).toBeNull();
      expect(el('#discourse-add-restart')).not.toBeNull();

      await click('#discourse-add-restart');

      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED, { status: 201, statusText: 'Created' });
      await settle(fixture);
      expect(textOf(el('#discourse-add-code'))).toBe('ABCD-EFGH');
    });

    it('names the 409 of a renewal for both of its causes and offers to start it again', async () => {
      await open(RENEW);

      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(alertText()).toContain('is not a Discourse account, or three connections with forums are already waiting');
      expect(el('#discourse-add-restart')).not.toBeNull();
    });

    it('says that the account is gone when the API no longer knows it', async () => {
      await open(RENEW);

      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(null, { status: 404, statusText: 'Not Found' });
      await settle(fixture);

      expect(alertText()).toContain('This account no longer exists in Distill');
      expect(el('#discourse-add-restart')).toBeNull();
    });
  });
});
