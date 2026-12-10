// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { CLOCK } from '../../../application/polling/clock.token';
import { WAIT } from '../../../application/polling/wait.token';
import { formatTime } from '../../../domain/helpers/date-format.helper';
import { MicrosoftSignInCompletion } from '../../../domain/models/microsoft/microsoft-sign-in-completion.interface';
import { MicrosoftSignInStart } from '../../../domain/models/microsoft/microsoft-sign-in-start.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { EndablePage } from '../../../testing/endable-page.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { DeviceCodeDialogComponent } from './device-code-dialog.component';

const START_URL = '/api/microsoft-sign-ins';
const COMPLETE_URL = '/api/microsoft-sign-ins/sign-in-1/complete';
const STARTED: MicrosoftSignInStart = {
  signInId: 'sign-in-1',
  userCode: 'ABCD-EFGH',
  verificationUri: 'https://microsoft.com/devicelogin',
  expiresUtc: '2026-11-26T10:15:00Z',
  intervalSeconds: 5,
};
const CREATED: MicrosoftSignInCompletion = { accountId: 'account-1', renewed: false, mailboxVerified: true };

describe('DeviceCodeDialogComponent', () => {
  let fixture: ComponentFixture<DeviceCodeDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let wait: ManualWait;
  let page: EndablePage;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let openWhenLeaving: boolean | null;

  beforeEach(async () => {
    wait = new ManualWait();
    page = new EndablePage();
    openWhenLeaving = null;
    const leave = (): void => {
      openWhenLeaving = fixture.componentInstance.signIn.requestOpen();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [DeviceCodeDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: NgbActiveModal, useValue: activeModal },
        page.provider,
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => Date.parse('2026-11-26T10:00:00Z') },
        englishTranslation(),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(DeviceCodeDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const statusText = (): string => textOf(el('#device-code-status'));
  const click = async (selector: string): Promise<void> => {
    el<HTMLButtonElement>(selector).click();
    await settle(fixture);
  };
  const startNew = async (started: MicrosoftSignInStart = STARTED): Promise<void> => {
    fixture.componentInstance.configure({ mode: 'new', displayName: 'Privat', mailboxAddress: 'privat@outlook.com' });
    await settle(fixture);
    http.expectOne({ method: 'POST', url: START_URL }).flush(started);
    await settle(fixture);
  };
  const ask = async (): Promise<TestRequest> => {
    wait.elapse();
    await settle(fixture);
    return http.expectOne({ method: 'POST', url: COMPLETE_URL });
  };
  const answer = async (status: number, body: MicrosoftSignInCompletion | null = null): Promise<void> => {
    (await ask()).flush(body, { status, statusText: 'answer' });
    await settle(fixture);
  };
  const failTransiently = async (): Promise<void> => {
    (await ask()).error(new ProgressEvent('error'));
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

  describe('the start', () => {
    it('sends the start and says that it is preparing, in a live region', async () => {
      fixture.componentInstance.configure({ mode: 'new', displayName: 'Privat', mailboxAddress: 'privat@outlook.com' });
      await settle(fixture);

      const request = http.expectOne({ method: 'POST', url: START_URL });
      expect(request.request.body).toEqual({ displayName: 'Privat', mailboxAddress: 'privat@outlook.com' });
      expect(textOf(el('.modal-title'))).toBe('Sign in with Microsoft: Privat');
      expect(statusText()).toBe('Preparing the sign-in …');
      expect(el('#device-code-status').getAttribute('aria-live')).toBe('polite');
      expect(el('#device-code-status').getAttribute('role')).toBe('status');
      request.flush(STARTED);
    });

    it('renews with POST /api/microsoft-sign-ins/accounts/{id}', async () => {
      fixture.componentInstance.configure({ mode: 'renew', accountId: 'a-1', displayName: 'Outlook' });
      await settle(fixture);

      http.expectOne({ method: 'POST', url: '/api/microsoft-sign-ins/accounts/a-1' }).flush(STARTED);
      await settle(fixture);
      expect(textOf(el('#device-code-value'))).toBe('ABCD-EFGH');
    });

    it('names a start that is refused (409) in plain words and offers no restart that cannot help', async () => {
      fixture.componentInstance.configure({ mode: 'new', displayName: 'Privat', mailboxAddress: 'privat@outlook.com' });
      await settle(fixture);
      http.expectOne(START_URL).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(statusText()).toContain('The Microsoft sign-in is switched off on this installation');
      expect(el('#device-code-restart')).toBeNull();
      expect(el('#device-code-value')).toBeNull();
    });
  });

  describe('the code and the link', () => {
    it('shows the code, the Microsoft page as a link in a new tab without referrer, the validity and that it waits', async () => {
      await startNew();

      expect(textOf(el('#device-code-value'))).toBe('ABCD-EFGH');
      const link = el<HTMLAnchorElement>('#device-code-link');
      expect(link.getAttribute('href')).toBe('https://microsoft.com/devicelogin');
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(textOf(el('.valid-until'))).toBe(`The code is valid until ${formatTime('2026-11-26T10:15:00Z', 'en')}.`);
      expect(statusText()).toBe('Waiting for your confirmation at Microsoft …');
      expect(textOf(el('.abandon-hint'))).toContain('the code simply runs out');
    });

    it.each(['javascript:alert(1)', 'https://evil.example/devicelogin', 'https://microsoft.com.evil.example/x', 'http://microsoft.com/devicelogin'])(
      'shows %s as plain text with a warning, never as a link',
      async (uri) => {
        await startNew({ ...STARTED, verificationUri: uri });

        expect(host.querySelector('a')).toBeNull();
        expect(textOf(el('.uri-text'))).toBe(uri);
        expect(textOf(el('.link-warning'))).toContain('does not belong to a sign-in page of Microsoft');
      },
    );

    it('shows a code with markup in it as plain text', async () => {
      await startNew({ ...STARTED, userCode: '<b>X</b>' });

      expect(textOf(el('#device-code-value'))).toBe('<b>X</b>');
      expect(host.querySelector('#device-code-value b')).toBeNull();
    });
  });

  describe('copying the code', () => {
    it('says "Copied" only after the clipboard took the code', async () => {
      const writeText = vi.fn(() => Promise.resolve());
      await withClipboard({ writeText }, async () => {
        await startNew();

        await click('#device-code-copy');
        await flushPromises();

        expect(writeText).toHaveBeenCalledWith('ABCD-EFGH');
        expect(textOf(el('#device-code-copy'))).toBe('Copied');
        expect(el('.copy-failed')).toBeNull();
      });
    });

    it('copies the code and opens Microsoft page in a new tab with one click on "Copy code and open Microsoft"', async () => {
      const writeText = vi.fn(() => Promise.resolve());
      await withClipboard({ writeText }, async () => {
        await startNew();
        const both = el<HTMLAnchorElement>('#device-code-copy-and-open');
        let opened = false;
        both.addEventListener('click', (event) => {
          opened = !event.defaultPrevented;
          event.preventDefault();
        });

        both.click();
        await flushPromises();

        expect(textOf(both)).toBe('Copy code and open Microsoft (opens in a new tab)');
        expect(both.getAttribute('href')).toBe('https://microsoft.com/devicelogin');
        expect(both.getAttribute('target')).toBe('_blank');
        expect(both.getAttribute('rel')).toBe('noopener noreferrer');
        expect(opened).toBe(true);
        expect(writeText).toHaveBeenCalledWith('ABCD-EFGH');
        expect(textOf(el('#device-code-copy'))).toBe('Copied');
        expect(el('#device-code-link')).not.toBeNull();
      });
    });

    it('still opens the page when the clipboard refuses, and says how to copy by hand', async () => {
      await withClipboard({ writeText: () => Promise.reject(new Error('denied')) }, async () => {
        await startNew();
        const both = el<HTMLAnchorElement>('#device-code-copy-and-open');
        let opened = false;
        both.addEventListener('click', (event) => {
          opened = !event.defaultPrevented;
          event.preventDefault();
        });

        both.click();
        await flushPromises();

        expect(opened).toBe(true);
        expect(textOf(el('.copy-failed'))).toContain('copy it by hand');
      });
    });

    it('hints to type the address on Microsoft page instead of picking it from the account list', async () => {
      await startNew();

      expect(textOf(el('.picker-hint'))).toContain('type the address');
    });

    it('says how to copy by hand when the clipboard refuses, and never says "Copied"', async () => {
      await withClipboard({ writeText: () => Promise.reject(new Error('denied')) }, async () => {
        await startNew();

        await click('#device-code-copy');
        await flushPromises();

        expect(textOf(el('#device-code-copy'))).toBe('Copy code');
        expect(textOf(el('.copy-failed'))).toContain('copy it by hand');
      });
    });

    it('says how to copy by hand when the clipboard throws at once', async () => {
      await withClipboard(
        {
          writeText: () => {
            throw new Error('blocked');
          },
        },
        async () => {
          await startNew();

          await click('#device-code-copy');

          expect(textOf(el('#device-code-copy'))).toBe('Copy code');
          expect(textOf(el('.copy-failed'))).toContain('copy it by hand');
        },
      );
    });

    it('says how to copy by hand when there is no clipboard', async () => {
      await withClipboard(undefined, async () => {
        await startNew();

        await click('#device-code-copy');

        expect(textOf(el('.copy-failed'))).toContain('copy it by hand');
      });
    });
  });

  describe('waiting', () => {
    it('says that the connection falters after one failure, and that Distill cannot be reached after three, with the code still shown', async () => {
      await startNew();

      await failTransiently();
      expect(statusText()).toBe('The connection to Distill is faltering; asking again in a moment.');
      await failTransiently();
      await failTransiently();

      expect(statusText()).toContain('Distill cannot be reached right now, so it is unknown whether the sign-in is finished.');
      expect(textOf(el('#device-code-value'))).toBe('ABCD-EFGH');
      await click('#device-code-retry');
      expect(statusText()).toBe('Waiting for your confirmation at Microsoft …');
      await answer(202);
    });

    it('says that it is done, offers the open links in Outlook and closes with the result on "Later"', async () => {
      await startNew();

      await answer(201, CREATED);

      expect(statusText()).toBe('Done. The mailbox is signed in and the connection is checked.');
      expect(el('#device-code-value')).toBeNull();
      expect(el('#device-code-test-now')).toBeNull();
      expect(textOf(el('#device-code-open-links-offer'))).toContain('So that you can open mails in Outlook straight from Distill');
      expect(textOf(el('#device-code-open-links-offer'))).toContain('"Privat"');
      expect(textOf(el('#device-code-open-links-intro'))).toContain('Read user basic mail');
      expect(el('#device-code-close')).toBeNull();
      await click('#device-code-later');
      expect(activeModal.close).toHaveBeenCalledWith({ completion: CREATED, testConnection: false, followUp: 'none' });
    });

    it('hands the setup of the open links to the opener with "Set up now"', async () => {
      await startNew();
      await answer(201, CREATED);

      await click('#device-code-set-up-now');

      expect(activeModal.close).toHaveBeenCalledWith({ completion: CREATED, testConnection: false, followUp: 'set-up-open-links' });
    });

    it('stores "Do not ask again" for the new mailbox and closes with that follow-up', async () => {
      await startNew();
      await answer(201, CREATED);

      await click('#device-code-dont-ask');
      const request = http.expectOne({ method: 'PUT', url: '/api/source-accounts/account-1/open-links-declined' });
      expect(request.request.body).toEqual({ declined: true });
      request.flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledWith({ completion: CREATED, testConnection: false, followUp: 'declined-open-links' });
    });

    it('says honestly that the mailbox could not be checked and offers the check', async () => {
      await startNew();
      const unverified = { ...CREATED, mailboxVerified: false };

      await answer(201, unverified);

      expect(statusText()).toContain('Distill could not check the mailbox right now');
      await click('#device-code-test-now');
      expect(activeModal.close).toHaveBeenCalledWith({ completion: unverified, testConnection: true, followUp: 'none' });
    });

    it('names a declined sign-in, offers a restart and closes without a result', async () => {
      await startNew();

      await answer(409);

      expect(statusText()).toBe("The sign-in was declined on Microsoft's page. You can try again.");
      expect(el('.status-failed')).not.toBeNull();
      await click('#device-code-restart');
      http.expectOne(START_URL).flush({ ...STARTED, signInId: 'sign-in-2' });
      await settle(fixture);
      expect(statusText()).toBe('Waiting for your confirmation at Microsoft …');
      await click('#device-code-close');
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(wait.pendingCount).toBe(0);
    });

    it('explains a mailbox that refused the login (424) clearly', async () => {
      await startNew();

      await answer(424);

      expect(statusText()).toContain('Microsoft signed you in, but the mailbox does not let Distill in');
      expect(statusText()).toContain('Forwarding and IMAP');
      expect(statusText()).toContain('Nothing was saved');
    });
  });

  describe('leaving', () => {
    it('abandons the sign-in when cancelled while waiting, and asks nothing any more', async () => {
      await startNew();

      expect(fixture.componentInstance.allowDismiss()).toBe(true);
      await click('#device-code-close');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(wait.pendingCount).toBe(0);
    });

    it('waits for the open answer, and when it adds the mailbox stays open with the "Open in Outlook" offer instead of closing', async () => {
      await startNew();
      const open = await ask();

      expect(fixture.componentInstance.allowDismiss()).toBe(false);
      await click('#device-code-close');
      expect(activeModal.dismiss).not.toHaveBeenCalled();
      expect(statusText()).toBe('Ending the sign-in …');
      open.flush(CREATED, { status: 201, statusText: 'Created' });
      await settle(fixture);

      expect(activeModal.close).not.toHaveBeenCalled();
      expect(activeModal.dismiss).not.toHaveBeenCalled();
      expect(statusText()).toBe('Done. The mailbox is signed in and the connection is checked.');
      expect(textOf(el('#device-code-open-links-offer'))).toContain('So that you can open mails in Outlook straight from Distill');
      await click('#device-code-later');
      expect(activeModal.close).toHaveBeenCalledWith({ completion: CREATED, testConnection: false, followUp: 'none' });
      expect(openWhenLeaving).toBe(false);
    });

    it('waits for the open answer of a renewal and then closes with its result', async () => {
      fixture.componentInstance.configure({ mode: 'renew', accountId: 'a-1', displayName: 'Privat' });
      await settle(fixture);
      http.expectOne({ method: 'POST', url: '/api/microsoft-sign-ins/accounts/a-1' }).flush(STARTED);
      await settle(fixture);
      const open = await ask();
      const renewed: MicrosoftSignInCompletion = { accountId: 'a-1', renewed: true, mailboxVerified: true };

      await click('#device-code-close');
      open.flush(renewed, { status: 200, statusText: 'OK' });
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledWith({ completion: renewed, testConnection: false, followUp: 'none' });
      expect(openWhenLeaving).toBe(false);
    });

    it('closes after the open answer when it was still waiting', async () => {
      await startNew();
      const open = await ask();
      await click('#device-code-close');

      open.flush(null, { status: 202, statusText: 'Accepted' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(wait.pendingCount).toBe(0);
    });

    it('closes by itself when the session ended during the start (401)', async () => {
      fixture.componentInstance.configure({ mode: 'new', displayName: 'Privat', mailboxAddress: 'privat@outlook.com' });
      await settle(fixture);
      http.expectOne(START_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(openWhenLeaving).toBe(false);
    });

    it('closes by itself when the session ended while it asked (401)', async () => {
      await startNew();

      (await ask()).flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(openWhenLeaving).toBe(false);
      expect(wait.pendingCount).toBe(0);
    });

    it('closes by itself and stops asking when the page behind it ended while it waits', async () => {
      await startNew();
      expect(activeModal.dismiss).not.toHaveBeenCalled();

      page.end();
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(wait.pendingCount).toBe(0);
    });

    it('waits for the open question when the page ended, then closes', async () => {
      await startNew();
      const open = await ask();

      page.end();
      await settle(fixture);
      expect(activeModal.dismiss).not.toHaveBeenCalled();
      expect(statusText()).toBe('Ending the sign-in …');

      open.flush(null, { status: 202, statusText: 'Accepted' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(wait.pendingCount).toBe(0);
    });

    it('hands the result over when Microsoft confirmed before the page ended', async () => {
      await startNew();
      await answer(201, CREATED);

      page.end();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledWith({ completion: CREATED, testConnection: false, followUp: 'none' });
      expect(activeModal.dismiss).not.toHaveBeenCalled();
    });
  });

  describe('the open-links mode', () => {
    const OPEN_LINKS_URL = '/api/microsoft-sign-ins/accounts/a-1/open-links';
    const startOpenLinks = async (): Promise<void> => {
      fixture.componentInstance.configure({ mode: 'open-links', accountId: 'a-1', displayName: 'Outlook' });
      await settle(fixture);
      http.expectOne({ method: 'POST', url: OPEN_LINKS_URL }).flush(STARTED);
      await settle(fixture);
    };

    it('starts with POST …/accounts/{id}/open-links, names the mailbox and explains the permission and the first-pass message', async () => {
      await startOpenLinks();

      expect(textOf(el('.modal-title'))).toBe('Set up opening in Outlook: Outlook');
      expect(textOf(el('#device-code-open-links-intro'))).toContain('Read user basic mail');
      expect(textOf(el('#device-code-open-links-intro'))).toContain('not the text, the preview and the attachments');
      expect(textOf(el('#device-code-open-links-redirect-hint'))).toContain('redirect_uri');
      expect(textOf(host.querySelectorAll('.steps li')[2])).toContain('allow "Read user basic mail"');
      expect(el('#device-code-value').textContent).toBe('ABCD-EFGH');
    });

    it('ends with its own done text and hands the completion over', async () => {
      await startOpenLinks();
      const done: MicrosoftSignInCompletion = { accountId: 'a-1', renewed: true, mailboxVerified: true, openLinksEnabled: true };

      (await ask()).flush(done, { status: 200, statusText: 'ok' });
      await settle(fixture);

      expect(statusText()).toBe('Done. Mails of this mailbox now open in Outlook on the web.');
      await click('#device-code-close');
      expect(activeModal.close).toHaveBeenCalledWith({ completion: done, testConnection: false, followUp: 'none' });
    });

    it('ends with a button that opens the mail when it was opened from a note', async () => {
      fixture.componentInstance.configure({ mode: 'open-links', accountId: 'a-1', displayName: 'Outlook', openMailAfter: true });
      await settle(fixture);
      http.expectOne({ method: 'POST', url: OPEN_LINKS_URL }).flush(STARTED);
      await settle(fixture);
      const done: MicrosoftSignInCompletion = { accountId: 'a-1', renewed: true, mailboxVerified: true, openLinksEnabled: true };

      (await ask()).flush(done, { status: 200, statusText: 'ok' });
      await settle(fixture);

      expect(textOf(el('#device-code-close'))).toBe('Open the mail in Outlook');
      await click('#device-code-close');
      expect(activeModal.close).toHaveBeenCalledWith({ completion: done, testConnection: false, followUp: 'none' });
    });

    describe('asked from a note (setup prompt first)', () => {
      const prompt = async (): Promise<void> => {
        fixture.componentInstance.configure({ mode: 'open-links', accountId: 'a-1', displayName: 'Main Email', ask: true, openMailAfter: true });
        await settle(fixture);
      };
      const DECLINE_URL = '/api/source-accounts/a-1/open-links-declined';

      it('explains the second permission and starts nothing before "Set up now"', async () => {
        await prompt();

        http.expectNone(OPEN_LINKS_URL);
        expect(textOf(el('#device-code-open-links-offer'))).toContain('"Main Email"');
        expect(textOf(el('#device-code-open-links-intro'))).toContain('Read user basic mail');
        expect(textOf(el('#device-code-later'))).toBe('Later');
        expect(textOf(el('#device-code-dont-ask'))).toBe('Do not ask again');
        expect(textOf(el('#device-code-set-up-now'))).toBe('Set up now');
        expect(el('#device-code-value')).toBeNull();
      });

      it('starts the open-links sign-in with "Set up now" and shows the code', async () => {
        await prompt();

        await click('#device-code-set-up-now');
        http.expectOne({ method: 'POST', url: OPEN_LINKS_URL }).flush(STARTED);
        await settle(fixture);

        expect(el('#device-code-value').textContent).toBe('ABCD-EFGH');
        expect(el('#device-code-set-up-now')).toBeNull();
      });

      it('closes without a result on "Later"', async () => {
        await prompt();

        await click('#device-code-later');

        expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
        expect(activeModal.close).not.toHaveBeenCalled();
      });

      it('stores "Do not ask again" and closes with that follow-up and no sign-in', async () => {
        await prompt();

        await click('#device-code-dont-ask');
        expect(el<HTMLButtonElement>('#device-code-set-up-now').disabled).toBe(true);
        expect(fixture.componentInstance.allowDismiss()).toBe(false);
        const request = http.expectOne({ method: 'PUT', url: DECLINE_URL });
        expect(request.request.body).toEqual({ declined: true });
        request.flush(null, { status: 204, statusText: 'No Content' });
        await settle(fixture);

        expect(activeModal.close).toHaveBeenCalledWith({ completion: null, testConnection: false, followUp: 'declined-open-links' });
      });

      it('says why when "Do not ask again" was refused and stays open', async () => {
        await prompt();

        await click('#device-code-dont-ask');
        http.expectOne({ method: 'PUT', url: DECLINE_URL }).flush(null, { status: 404, statusText: 'Not Found' });
        await settle(fixture);

        expect(textOf(el('#device-code-decline-error'))).toBe('This account no longer exists in Distill. The list has been reloaded.');
        expect(activeModal.close).not.toHaveBeenCalled();
        expect(el<HTMLButtonElement>('#device-code-set-up-now').disabled).toBe(false);
      });
    });

    it('says that the new sign-in could not be proven on 422 and offers to start again', async () => {
      await startOpenLinks();

      (await ask()).flush({ kind: 'OpenLinksNotVerified' }, { status: 422, statusText: 'unprocessable' });
      await settle(fixture);

      expect(statusText()).toContain('could not check the mailbox with the new sign-in');
      expect(statusText()).not.toContain('already has a mailbox');
      expect(el('#device-code-restart')).not.toBeNull();
    });

    it('offers the open links also after a new mailbox that could not be checked, beside the check', async () => {
      await startNew();
      const unverified = { ...CREATED, mailboxVerified: false };

      await answer(201, unverified);

      expect(textOf(el('#device-code-open-links-offer'))).toContain('So that you can open mails in Outlook straight from Distill');
      expect(el('#device-code-test-now')).not.toBeNull();
      await click('#device-code-set-up-now');
      expect(activeModal.close).toHaveBeenCalledWith({ completion: unverified, testConnection: false, followUp: 'set-up-open-links' });
    });

    it('shows none of it for a renewal and for a new mailbox', async () => {
      await startNew();

      expect(el('#device-code-open-links-intro')).toBeNull();
      expect(el('#device-code-open-links-redirect-hint')).toBeNull();
      expect(textOf(el('.modal-title'))).toBe('Sign in with Microsoft: Privat');
      expect(textOf(host.querySelectorAll('.steps li')[2])).toBe('Sign in there with exactly the Microsoft account of this mailbox and allow access. This window then continues by itself.');
    });
  });
});
