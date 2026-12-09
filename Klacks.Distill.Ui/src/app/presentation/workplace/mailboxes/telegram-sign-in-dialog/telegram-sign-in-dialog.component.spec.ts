// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ChangeDetectionStrategy, Component, inject, Injector } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal, NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { CLOCK } from '../../../../application/polling/clock.token';
import { WAIT } from '../../../../application/polling/wait.token';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { EndablePage } from '../../../../testing/endable-page.testing';
import { ManualWait } from '../../../../testing/manual-wait.testing';
import { inModal, modalAccessibleName, modalIsOpen, nextFrame, noAnimationProvider, pressEscapeInModal, renderAll } from '../../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { TelegramSignInDialogRequest } from './telegram-sign-in-dialog-request.type';
import { TelegramSignInDialogComponent } from './telegram-sign-in-dialog.component';

const START_URL = '/api/telegram-sign-ins';
const RENEW_URL = '/api/telegram-sign-ins/accounts/a-9';
const CODE_URL = '/api/telegram-sign-ins/s-1/code';
const RESEND_URL = '/api/telegram-sign-ins/s-1/code/resend';
const PASSWORD_URL = '/api/telegram-sign-ins/s-1/password';
const CANCEL_URL = '/api/telegram-sign-ins/s-1/cancel';
const LIST_URL = '/api/source-accounts';
const NOW_MS = Date.parse('2026-11-28T10:00:00Z');
const HASH = 'abcdef0123456789abcdef0123456789';
const PHONE_TYPED = '+41 79 123 45 67';
const PHONE_SENT = '+41791234567';
const CODE = '58213';
const PASSWORD = 'zwei Schritte geheim';
const STARTED = { signInId: 's-1', codeDelivery: 'App', expiresUtc: '2026-11-28T10:10:00Z', resendAfterSeconds: 60 };
const CREATED = { accountId: 'a-1', renewed: false, displayName: 'Mein Telegram' };
const RENEWED = { accountId: 'a-9', renewed: true, displayName: 'Privat' };
const DEVICE = 'Klacks Distill (read-only)';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const WAITING = { 'X-Distill-Sign-In': 'waiting' };
const ENDED = { 'X-Distill-Sign-In': 'ended' };

describe('TelegramSignInDialogComponent', () => {
  let fixture: ComponentFixture<TelegramSignInDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let wait: ManualWait;
  let page: EndablePage;
  let now: number;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };

  beforeEach(async () => {
    wait = new ManualWait();
    page = new EndablePage();
    now = NOW_MS;
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [TelegramSignInDialogComponent],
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
    fixture = TestBed.createComponent(TelegramSignInDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  });

  afterEach(() => {
    answerList();
    http.verify({ ignoreCancelled: true });
    vi.restoreAllMocks();
  });

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const has = (selector: string): boolean => host.querySelector(selector) !== null;
  const text = (): string => textOf(host);
  const errorText = (): string => textOf(el('#telegram-sign-in-error'));
  const statusText = (): string => textOf(el('#telegram-sign-in-status'));
  const click = async (selector: string): Promise<void> => {
    el<HTMLButtonElement>(selector).click();
    await settle(fixture);
  };
  const type = async (selector: string, value: string): Promise<void> => {
    typeInto(el<HTMLInputElement>(selector), value);
    await settle(fixture);
  };
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST_URL }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };
  const openNew = async (): Promise<void> => {
    fixture.componentInstance.configure({ mode: 'new' });
    await settle(fixture);
  };
  const toPhone = async (): Promise<void> => {
    await openNew();
    await click('#telegram-sign-in-understood');
    await click('#telegram-sign-in-next');
    await click('#telegram-sign-in-next');
    await type('#telegram-sign-in-api-id', '2040');
    await type('#telegram-sign-in-api-hash', HASH);
    await type('#telegram-sign-in-name', 'Mein Telegram');
    await click('#telegram-sign-in-next');
  };
  const requestCode = async (): Promise<TestRequest> => {
    await type('#telegram-sign-in-phone', PHONE_TYPED);
    await click('#telegram-sign-in-request-code');
    return http.expectOne({ method: 'POST', url: START_URL });
  };
  const toCode = async (): Promise<void> => {
    await toPhone();
    (await requestCode()).flush(STARTED);
    await settle(fixture);
  };
  const sendCode = async (value = CODE): Promise<TestRequest> => {
    await type('#telegram-sign-in-code', value);
    await click('#telegram-sign-in-submit-code');
    return http.expectOne({ method: 'POST', url: CODE_URL });
  };
  const answer = async (request: TestRequest, body: Parameters<TestRequest['flush']>[0], status: number, headers: Record<string, string> = {}): Promise<void> => {
    request.flush(body, { status, statusText: 'answer', headers });
    await settle(fixture);
  };
  const expectExactlyOneCancel = async (): Promise<void> => {
    http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
    await settle(fixture);
    fixture.destroy();
    http.expectNone(CANCEL_URL);
  };
  const expectNoCancelEvenAfterDestroy = (): void => {
    http.expectNone(CANCEL_URL);
    fixture.destroy();
    http.expectNone(CANCEL_URL);
  };

  describe('the first screen', () => {
    it('says what Distill reads and does not, that it sends no message, never uses AI, and the risk', async () => {
      await openNew();

      expect(textOf(el('#telegram-sign-in-title'))).toBe('Connect Telegram');
      expect(text()).toContain('private messages sent to you');
      expect(text()).toContain('Secret chats never reach Distill');
      expect(text()).toContain('Distill never sends a message through this account, never marks anything as read and does not itself send a request that sets your online status.');
      expect(text()).not.toContain('makes no request that sets your online status');
      expect(text()).toContain('has not been checked with a real account yet');
      expect(text()).toContain('Distill asks Telegram to end its sign-in not only when you remove the account but also when you sign in again (the replaced one) or a sign-in fails that Telegram may already have accepted.');
      expect(text()).toContain('A new Telegram account runs without AI: Telegram messages do not reach an AI until you switch that on yourself, for this account only, with the mode icon in the list. Distill shows a warning first.');
      expect(text()).not.toContain('not possible yet');
      expect(text()).toContain(DEVICE);
      expect(text()).toContain('The risk is yours.');
      expect(text()).not.toContain('nur lesen');
      expect(text()).not.toContain('receives no updates');
      expect(text()).not.toContain('never sends anything');
      expect(text()).not.toContain('never changes your online status');
      expect(text()).not.toContain('expires');
      expect(text()).not.toContain('90 days');
    });

    it('goes on only after "I have read and understood this" is ticked', async () => {
      await openNew();

      expect(el<HTMLButtonElement>('#telegram-sign-in-next').disabled).toBe(true);
      await click('#telegram-sign-in-understood');
      expect(el<HTMLButtonElement>('#telegram-sign-in-next').disabled).toBe(false);
      await click('#telegram-sign-in-next');

      expect(textOf(el('#telegram-sign-in-step-heading'))).toBe('Get your own access from Telegram');
    });
  });

  describe('the guide to my.telegram.org', () => {
    it('opens the fixed address in a new tab without opener and referrer', async () => {
      await openNew();
      await click('#telegram-sign-in-understood');
      await click('#telegram-sign-in-next');

      const link = el<HTMLAnchorElement>('#telegram-sign-in-my-telegram');
      expect(link.getAttribute('href')).toBe('https://my.telegram.org');
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(text()).toContain('API development tools');
    });
  });

  describe('the entry of api_id and api_hash', () => {
    const toEntry = async (): Promise<void> => {
      await openNew();
      await click('#telegram-sign-in-understood');
      await click('#telegram-sign-in-next');
      await click('#telegram-sign-in-next');
    };

    it('refuses a wrong api_id or api_hash without sending anything', async () => {
      await toEntry();
      await type('#telegram-sign-in-api-id', '12a');
      await type('#telegram-sign-in-api-hash', HASH);
      await click('#telegram-sign-in-next');

      expect(errorText()).toContain('The api_id is a number with at most 10 digits.');
      expect(has('#telegram-sign-in-api-id')).toBe(true);

      await type('#telegram-sign-in-api-id', '2040');
      await type('#telegram-sign-in-api-hash', HASH.toUpperCase());
      await click('#telegram-sign-in-next');
      expect(errorText()).toContain('The api_hash has exactly 32 characters');
      http.expectNone(START_URL);
    });

    it('shows the api_hash as a plain text field that browsers and password managers leave alone, and says how both are stored', async () => {
      await toEntry();

      const hash = el<HTMLInputElement>('#telegram-sign-in-api-hash');
      expect(hash.type).toBe('text');
      expect(hash.getAttribute('autocomplete')).toBe('off');
      expect(hash.getAttribute('spellcheck')).toBe('false');
      expect(hash.getAttribute('autocapitalize')).toBe('off');
      expect(hash.getAttribute('autocorrect')).toBe('off');
      expect(hash.hasAttribute('data-1p-ignore')).toBe(true);
      expect(hash.getAttribute('data-lpignore')).toBe('true');
      expect(hash.hasAttribute('data-bwignore')).toBe(true);
      expect(hash.getAttribute('data-form-type')).toBe('other');
      expect(has('#telegram-sign-in-api-hash-toggle')).toBe(false);
      expect(text()).toContain('stores the api_hash encrypted and the api_id as a number');
    });

    it('has no password field on the access screen and the entry screen, so no browser offers to save the api_hash', async () => {
      await openNew();
      await click('#telegram-sign-in-understood');
      await click('#telegram-sign-in-next');
      expect(textOf(el('#telegram-sign-in-step-heading'))).toBe('Get your own access from Telegram');
      expect(has('input[type="password"]')).toBe(false);

      await click('#telegram-sign-in-next');
      expect(has('#telegram-sign-in-api-hash')).toBe(true);
      expect(has('input[type="password"]')).toBe(false);
    });
  });

  describe('the phone number', () => {
    it('refuses a number without a country code without sending anything', async () => {
      await toPhone();
      await type('#telegram-sign-in-phone', '079 123 45 67');
      await click('#telegram-sign-in-request-code');

      expect(errorText()).toContain('Enter the number with the country code');
      http.expectNone(START_URL);
    });

    it('sends the name, api_id, api_hash and the number as "+" and digits, and says that it is asking', async () => {
      await toPhone();
      const request = await requestCode();

      expect(request.request.body).toEqual({ displayName: 'Mein Telegram', apiId: '2040', apiHash: HASH, phoneNumber: PHONE_SENT });
      expect(statusText()).toBe('Distill is asking Telegram for the code …');
      expect(el<HTMLInputElement>('#telegram-sign-in-phone').disabled).toBe(true);
      request.flush(STARTED);
    });

    it('says that only the last two digits are kept', async () => {
      await toPhone();

      expect(text()).toContain('stores only its last two digits');
    });
  });

  describe('the code', () => {
    it('shows the delivery, the validity and the warning, with a one-time-code field for digits', async () => {
      await toCode();

      const field = el<HTMLInputElement>('#telegram-sign-in-code');
      expect(field.getAttribute('autocomplete')).toBe('one-time-code');
      expect(field.getAttribute('inputmode')).toBe('numeric');
      expect(text()).toContain('The code comes to your Telegram app');
      expect(text()).toContain('Telegram invalidates a forwarded code at once');
      expect(text()).toContain('Distill does not store it');
      expect(text()).toMatch(/waits for the code until \S+/);
    });

    it('empties the api_hash once the code was requested', async () => {
      await toCode();

      expect(fixture.componentInstance.apiHash()).toBe('');
    });

    it('empties the code field before the request leaves, and says that it checks', async () => {
      await toCode();
      const request = await sendCode(' 58 213 ');

      expect(request.request.body).toEqual({ code: CODE });
      expect(el<HTMLInputElement>('#telegram-sign-in-code').value).toBe('');
      expect(fixture.componentInstance.code()).toBe('');
      expect(statusText()).toBe('Distill is checking the code with Telegram …');
      request.flush(CREATED, { status: 201, statusText: 'Created', headers: ENDED });
    });

    it('never sends an empty code, which would be a resend at Telegram', async () => {
      await toCode();
      await type('#telegram-sign-in-code', '   ');
      await click('#telegram-sign-in-submit-code');

      http.expectNone(CODE_URL);
      expect(errorText()).toContain('The code consists of digits only');
    });

    it('says that a wrong code is wrong and stays while the API waits, with the field still empty', async () => {
      await toCode();
      await answer(await sendCode(), { kind: 'CodeInvalid' }, 422, WAITING);

      expect(errorText()).toBe('The code is wrong. Try again.');
      expect(has('#telegram-sign-in-code')).toBe(true);
      expect(el<HTMLInputElement>('#telegram-sign-in-code').value).toBe('');
      expect(fixture.componentInstance.code()).toBe('');
      http.expectNone(CANCEL_URL);
    });

    it('says three times wrong and starts again at the entry when the API ended the sign-in', async () => {
      await toCode();
      await answer(await sendCode(), { kind: 'CodeInvalid' }, 422, ENDED);

      expect(errorText()).toContain('The code was wrong three times');
      expect(has('#telegram-sign-in-api-hash')).toBe(true);
      http.expectNone(CANCEL_URL);
    });

    it('offers a new code only after the countdown, names the wait, and announces only when it is ready', async () => {
      await toCode();

      const resend = el<HTMLButtonElement>('#telegram-sign-in-resend');
      expect(resend.disabled).toBe(true);
      expect(textOf(resend)).toContain('1 minute');
      expect(statusText()).toBe('');

      now += 60_000;
      wait.elapse();
      await settle(fixture);
      expect(el<HTMLButtonElement>('#telegram-sign-in-resend').disabled).toBe(false);
      expect(statusText()).toBe('You can ask for a new code now.');

      await click('#telegram-sign-in-resend');
      await answer(http.expectOne({ method: 'POST', url: RESEND_URL }), { resendAfterSeconds: 120 }, 200, WAITING);
      expect(statusText()).toBe('Telegram is sending you a new code. Use the newest one.');
      expect(textOf(el('#telegram-sign-in-code-delivery'))).toBe('Telegram is sending a new code. It may come another way than the first one.');
      expect(textOf(el('#telegram-sign-in-resend'))).toContain('2 minutes');
    });

    it('keeps the ticking wait out of every live region', async () => {
      await toCode();

      expect(el('#telegram-sign-in-resend').closest('[aria-live]')).toBeNull();
      now += 1_000;
      wait.elapse();
      await settle(fixture);
      expect(textOf(el('#telegram-sign-in-resend'))).toContain('59 seconds');
      expect(statusText()).toBe('');
    });

    it('turns the new code off and says that the code already sent stays valid when Telegram has no further delivery', async () => {
      await toCode();
      now += 60_000;
      wait.elapse();
      await settle(fixture);
      await click('#telegram-sign-in-resend');
      await answer(http.expectOne(RESEND_URL), { kind: 'NoFurtherDelivery' }, 409, WAITING);

      expect(errorText()).toContain('The code you already received stays valid');
      expect(el<HTMLButtonElement>('#telegram-sign-in-resend').disabled).toBe(true);
      expect(statusText()).not.toContain('You can ask for a new code now.');
      expect(has('#telegram-sign-in-code')).toBe(true);
    });

    it('restarts at the entry after the code expired, because the api_hash was emptied when the code was sent', async () => {
      await toCode();
      await answer(await sendCode(), null, 410, ENDED);

      expect(has('#telegram-sign-in-api-hash')).toBe(true);
      expect(fixture.componentInstance.apiId()).toBe('2040');
      expect(errorText()).toContain('The code has expired');
    });
  });

  describe('the two-step password', () => {
    const toPassword = async (): Promise<void> => {
      await toCode();
      await answer(await sendCode(), { next: 'Password' }, 202, WAITING);
    };

    it('asks for the password in a hidden field and says that it is not stored', async () => {
      await toPassword();

      const field = el<HTMLInputElement>('#telegram-sign-in-password');
      expect(field.type).toBe('password');
      expect(field.getAttribute('autocomplete')).toBe('off');
      expect(field.hasAttribute('data-1p-ignore')).toBe(true);
      expect(text()).toContain('checks it with Telegram. Distill does not store it');
      expect(text()).not.toContain('passes it to Telegram');
    });

    it('empties the password before the request leaves and finishes', async () => {
      await toPassword();
      await type('#telegram-sign-in-password', PASSWORD);
      await click('#telegram-sign-in-submit-password');

      const request = http.expectOne({ method: 'POST', url: PASSWORD_URL });
      expect(request.request.body).toEqual({ password: PASSWORD });
      expect(el<HTMLInputElement>('#telegram-sign-in-password').value).toBe('');
      expect(fixture.componentInstance.password()).toBe('');
      await answer(request, CREATED, 201, ENDED);

      expect(textOf(el('#telegram-sign-in-step-heading'))).toBe('Connected');
    });

    it('keeps the password field empty after a wrong password', async () => {
      await toPassword();
      await type('#telegram-sign-in-password', PASSWORD);
      await click('#telegram-sign-in-submit-password');
      await answer(http.expectOne(PASSWORD_URL), { kind: 'PasswordInvalid' }, 422, WAITING);

      expect(errorText()).toBe('The password is wrong. Try again.');
      expect(el<HTMLInputElement>('#telegram-sign-in-password').value).toBe('');
      expect(fixture.componentInstance.password()).toBe('');
    });

    it('never sends a password of white space only', async () => {
      await toPassword();
      await type('#telegram-sign-in-password', '   ');
      await click('#telegram-sign-in-submit-password');

      http.expectNone(PASSWORD_URL);
      expect(errorText()).toContain('Enter your password');
    });

    it('goes back to the code when the API says it still waits for the code', async () => {
      await toPassword();
      await type('#telegram-sign-in-password', PASSWORD);
      await click('#telegram-sign-in-submit-password');
      await answer(http.expectOne(PASSWORD_URL), { title: 'Conflict', status: 409 }, 409, WAITING);

      expect(has('#telegram-sign-in-code')).toBe(true);
      expect(errorText()).toContain('Telegram is still waiting for the code');
    });
  });

  describe('done', () => {
    it('names the account, says no AI, the device and the first-pass rule, and closes with the result', async () => {
      await toCode();
      await answer(await sendCode(), CREATED, 201, ENDED);

      expect(text()).toContain('"Mein Telegram" is connected with Telegram.');
      expect(text()).toContain('not read by an AI, unless you switch AI on for this account yourself with the mode icon in the list (a warning comes first)');
      expect(text()).not.toContain('for now');
      expect(text()).toContain(`Telegram should now list the device "${DEVICE}" under Settings › Devices.`);
      expect(text()).not.toContain('Telegram now lists');
      expect(text()).toContain('at most 50 messages from the 7 days before');
      await click('#telegram-sign-in-finish');

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'a-1', renewed: false, displayName: 'Mein Telegram' });
      expectNoCancelEvenAfterDestroy();
    });

    it('closes with the result and cancels nothing when the done screen is left through allowDismiss', async () => {
      await toCode();
      await answer(await sendCode(), CREATED, 201, ENDED);

      expect(fixture.componentInstance.allowDismiss()).toBe(false);

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'a-1', renewed: false, displayName: 'Mein Telegram' });
      expect(activeModal.dismiss).not.toHaveBeenCalled();
      expectNoCancelEvenAfterDestroy();
    });
  });

  describe('a new sign-in of an existing account', () => {
    const openRenew = async (): Promise<void> => {
      fixture.componentInstance.configure({ mode: 'renew', accountId: 'a-9', displayName: 'Privat' });
      await settle(fixture);
    };

    it('starts at the phone number, names the account and sends only the number', async () => {
      await openRenew();

      expect(textOf(el('#telegram-sign-in-title'))).toBe('Sign in to Telegram again: Privat');
      expect(has('#telegram-sign-in-back')).toBe(false);
      expect(text()).toContain('remove this account and add it again');
      await type('#telegram-sign-in-phone', PHONE_TYPED);
      await click('#telegram-sign-in-request-code');

      const request = http.expectOne({ method: 'POST', url: RENEW_URL });
      expect(request.request.body).toEqual({ phoneNumber: PHONE_SENT });
      request.flush(STARTED);
    });

    it('says when the old entry may still be listed under Devices', async () => {
      await openRenew();
      await type('#telegram-sign-in-phone', PHONE_TYPED);
      await click('#telegram-sign-in-request-code');
      http.expectOne(RENEW_URL).flush(STARTED);
      await settle(fixture);
      await answer(await sendCode(), RENEWED, 200, { 'X-Distill-Remote-Logout': 'failed', ...ENDED });

      expect(text()).toContain('"Privat" is signed in to Telegram again.');
      expect(text()).toContain('end the older one');
      expect(text()).not.toContain('at most 50 messages from the 7 days before');
    });

    it('says that a renewal is already running on 409', async () => {
      await openRenew();
      await type('#telegram-sign-in-phone', PHONE_TYPED);
      await click('#telegram-sign-in-request-code');
      await answer(http.expectOne(RENEW_URL), null, 409);

      expect(errorText()).toBe(
        'A new sign-in is already running for this account, perhaps in another window. Finish or cancel it (closing a browser tab does not cancel it) or wait until it ends by itself (at most about 11 minutes).',
      );
    });

    it('goes back to the phone number, never to the entry, after the code expired', async () => {
      await openRenew();
      await type('#telegram-sign-in-phone', PHONE_TYPED);
      await click('#telegram-sign-in-request-code');
      http.expectOne(RENEW_URL).flush(STARTED);
      await settle(fixture);
      await answer(await sendCode(), null, 410, ENDED);

      expect(has('#telegram-sign-in-phone')).toBe(true);
      expect(has('#telegram-sign-in-api-hash')).toBe(false);
      expect(errorText()).toContain('The code has expired');
    });

    it('says that the stored access cannot be used, and offers no new start', async () => {
      await openRenew();
      await type('#telegram-sign-in-phone', PHONE_TYPED);
      await click('#telegram-sign-in-request-code');
      await answer(http.expectOne(RENEW_URL), { kind: 'ApiCredentialsInvalid' }, 422);

      expect(errorText()).toContain('Distill can no longer use the stored access');
      expect(has('#telegram-sign-in-restart')).toBe(false);
      expect(has('#telegram-sign-in-close')).toBe(true);
    });
  });

  describe('a start that Telegram or Distill refuses for now', () => {
    it('says that two sign-ins already wait', async () => {
      await toPhone();
      await answer(await requestCode(), { kind: 'TooManyWaiting' }, 429);

      expect(errorText()).toBe(
        'Two Telegram sign-ins are already waiting. Finish or cancel another sign-in (closing a browser tab does not cancel it) or wait until one ends by itself (at most about 11 minutes), then try again.',
      );
      expect(has('#telegram-sign-in-phone')).toBe(true);
    });

    it('names the wait of the closed sign-in gate', async () => {
      await toPhone();
      await answer(await requestCode(), null, 429, { 'Retry-After': '90' });

      expect(errorText()).toBe('Telegram is slowing down requests right now. Try again in 1 minute 30 seconds.');
    });
  });

  describe('answers that may leave a session at Telegram', () => {
    it('tells the user to look under Devices when the session may remain', async () => {
      await toCode();
      await answer(await sendCode(), { kind: 'SessionMayRemain' }, 502, ENDED);

      expect(errorText()).toContain('Distill could not make sure that Telegram ended it too.');
      expect(textOf(el('#telegram-sign-in-devices-hint'))).toBe(
        'In Telegram under Settings › Devices, end the newest entry named "Klacks Distill (read-only)". If you already have a working Telegram account in Distill, leave its older entry.',
      );
    });

    it('says that it is unclear when the code got no answer, and offers only a new start and close', async () => {
      await toCode();
      (await sendCode()).error(new ProgressEvent('error'));
      await settle(fixture);

      expect(errorText()).toBe(
        'Distill did not answer properly, so it is open whether the sign-in worked. The list has been reloaded. Close this window: if the account is in the list, it is connected; if not, start again.',
      );
      expect(has('#telegram-sign-in-restart')).toBe(true);
      expect(has('#telegram-sign-in-submit-code')).toBe(false);
      await click('#telegram-sign-in-restart');

      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
      expect(has('#telegram-sign-in-entry-form')).toBe(true);
      fixture.destroy();
      http.expectNone(CANCEL_URL);
    });
  });

  describe('restarts', () => {
    it('goes back to the entry after wrong credentials, with the sentence', async () => {
      await toPhone();
      await answer(await requestCode(), { kind: 'ApiCredentialsInvalid' }, 422);

      expect(has('#telegram-sign-in-api-id')).toBe(true);
      expect(errorText()).toContain('The api_id or the api_hash is wrong.');
    });

    it('empties the api_hash and shows the access screen of a new account when the clock does not fit, after the code was sent', async () => {
      await toPhone();
      const request = await requestCode();
      expect(fixture.componentInstance.apiHash()).toBe(HASH);
      request.flush({ ...STARTED, expiresUtc: '2026-11-28T10:20:00Z' });
      await settle(fixture);

      expect(errorText()).toContain('its validity does not fit');
      expect(fixture.componentInstance.apiHash()).toBe('');
      expect(has('#telegram-sign-in-api-hash')).toBe(true);
      expect(el<HTMLInputElement>('#telegram-sign-in-api-hash').value).toBe('');
      expect(has('#telegram-sign-in-phone')).toBe(false);
      await expectExactlyOneCancel();
    });

    it('returns a renewal to the phone screen when the clock does not fit', async () => {
      fixture.componentInstance.configure({ mode: 'renew', accountId: 'a-9', displayName: 'Privat' });
      await settle(fixture);
      await type('#telegram-sign-in-phone', PHONE_TYPED);
      await click('#telegram-sign-in-request-code');
      http.expectOne(RENEW_URL).flush({ ...STARTED, expiresUtc: '2026-11-28T10:20:00Z' });
      await settle(fixture);

      expect(errorText()).toContain('its validity does not fit');
      expect(has('#telegram-sign-in-phone')).toBe(true);
      expect(has('#telegram-sign-in-api-hash')).toBe(false);
      await expectExactlyOneCancel();
    });

    it('goes to the entry when a restart needs the api_hash again', async () => {
      await toCode();
      await answer(await sendCode(), { kind: 'NotRegistered' }, 422, ENDED);

      expect(has('#telegram-sign-in-api-hash')).toBe(true);
      expect(errorText()).toContain('There is no Telegram account with this number yet.');
      http.expectNone(CANCEL_URL);
    });
  });

  describe('focus', () => {
    const focusedId = (): string => (document.activeElement as HTMLElement | null)?.id ?? '';

    it('moves the focus to the heading or the first field of each new screen', async () => {
      await openNew();
      expect(el('#telegram-sign-in-step-heading').hasAttribute('ngbautofocus')).toBe(true);
      await click('#telegram-sign-in-understood');
      await click('#telegram-sign-in-next');
      expect(focusedId()).toBe('telegram-sign-in-step-heading');
      await click('#telegram-sign-in-next');
      expect(focusedId()).toBe('telegram-sign-in-api-id');
      await type('#telegram-sign-in-api-id', '2040');
      await type('#telegram-sign-in-api-hash', HASH);
      await click('#telegram-sign-in-next');
      expect(focusedId()).toBe('telegram-sign-in-phone');
      (await requestCode()).flush(STARTED);
      await settle(fixture);
      expect(focusedId()).toBe('telegram-sign-in-code');
      await answer(await sendCode(), { next: 'Password' }, 202, WAITING);
      expect(focusedId()).toBe('telegram-sign-in-password');
    });

    it('puts the focus into the api_id field after a restart that needs the access again', async () => {
      await toCode();
      await answer(await sendCode(), { kind: 'NotRegistered' }, 422, ENDED);

      expect(focusedId()).toBe('telegram-sign-in-api-id');
    });

    it('puts the focus back into the code field after a wrong code, which keeps the same screen', async () => {
      await toCode();
      await type('#telegram-sign-in-code', CODE);
      el<HTMLButtonElement>('#telegram-sign-in-submit-code').focus();
      await click('#telegram-sign-in-submit-code');
      const request = http.expectOne({ method: 'POST', url: CODE_URL });
      expect(focusedId()).not.toBe('telegram-sign-in-code');

      await answer(request, { kind: 'CodeInvalid' }, 422, WAITING);

      expect(errorText()).toBe('The code is wrong. Try again.');
      expect(focusedId()).toBe('telegram-sign-in-code');
    });

    it('puts the focus back into the password field after a wrong password', async () => {
      await toCode();
      await answer(await sendCode(), { next: 'Password' }, 202, WAITING);
      await type('#telegram-sign-in-password', PASSWORD);
      el<HTMLButtonElement>('#telegram-sign-in-submit-password').focus();
      await click('#telegram-sign-in-submit-password');
      const request = http.expectOne({ method: 'POST', url: PASSWORD_URL });
      expect(focusedId()).not.toBe('telegram-sign-in-password');

      await answer(request, { kind: 'PasswordInvalid' }, 422, WAITING);

      expect(errorText()).toBe('The password is wrong. Try again.');
      expect(focusedId()).toBe('telegram-sign-in-password');
    });

    it('puts the focus back into the phone field after a start that Distill refuses on the same screen', async () => {
      await toPhone();
      await type('#telegram-sign-in-phone', PHONE_TYPED);
      el<HTMLButtonElement>('#telegram-sign-in-request-code').focus();
      await click('#telegram-sign-in-request-code');
      const request = http.expectOne({ method: 'POST', url: START_URL });
      expect(focusedId()).not.toBe('telegram-sign-in-phone');

      await answer(request, { kind: 'TooManyWaiting' }, 429);

      expect(errorText()).toContain('Two Telegram sign-ins are already waiting.');
      expect(focusedId()).toBe('telegram-sign-in-phone');
    });
  });

  describe('fields in error', () => {
    const invalid = (selector: string): string | null => el(selector).getAttribute('aria-invalid');

    it('marks only the api_id while its error is shown, then only the api_hash', async () => {
      await openNew();
      await click('#telegram-sign-in-understood');
      await click('#telegram-sign-in-next');
      await click('#telegram-sign-in-next');
      expect(invalid('#telegram-sign-in-api-id')).toBeNull();
      expect(invalid('#telegram-sign-in-api-hash')).toBeNull();

      await type('#telegram-sign-in-api-id', '12a');
      await type('#telegram-sign-in-api-hash', HASH);
      await click('#telegram-sign-in-next');
      expect(invalid('#telegram-sign-in-api-id')).toBe('true');
      expect(invalid('#telegram-sign-in-api-hash')).toBeNull();

      await type('#telegram-sign-in-api-id', '2040');
      await type('#telegram-sign-in-api-hash', 'abc');
      await click('#telegram-sign-in-next');
      expect(invalid('#telegram-sign-in-api-id')).toBeNull();
      expect(invalid('#telegram-sign-in-api-hash')).toBe('true');
    });

    it('marks the phone field for a number the browser refuses and for a number Telegram refuses', async () => {
      await toPhone();
      expect(invalid('#telegram-sign-in-phone')).toBeNull();
      await type('#telegram-sign-in-phone', '079 123 45 67');
      await click('#telegram-sign-in-request-code');
      expect(invalid('#telegram-sign-in-phone')).toBe('true');

      await type('#telegram-sign-in-phone', PHONE_TYPED);
      await click('#telegram-sign-in-request-code');
      await answer(http.expectOne({ method: 'POST', url: START_URL }), { kind: 'PhoneNumberInvalid' }, 422);
      expect(errorText()).not.toBe('');
      expect(invalid('#telegram-sign-in-phone')).toBe('true');
    });

    it('marks the code field after a wrong code and after an empty one, and not before', async () => {
      await toCode();
      expect(invalid('#telegram-sign-in-code')).toBeNull();
      await type('#telegram-sign-in-code', '   ');
      await click('#telegram-sign-in-submit-code');
      expect(invalid('#telegram-sign-in-code')).toBe('true');

      await answer(await sendCode(), { kind: 'CodeInvalid' }, 422, WAITING);
      expect(invalid('#telegram-sign-in-code')).toBe('true');
    });

    it('marks the password field after a wrong password, and not before', async () => {
      await toCode();
      await answer(await sendCode(), { next: 'Password' }, 202, WAITING);
      expect(invalid('#telegram-sign-in-password')).toBeNull();
      await type('#telegram-sign-in-password', PASSWORD);
      await click('#telegram-sign-in-submit-password');
      await answer(http.expectOne(PASSWORD_URL), { kind: 'PasswordInvalid' }, 422, WAITING);

      expect(invalid('#telegram-sign-in-password')).toBe('true');
    });

    it('marks no code field for a problem that is not about the code', async () => {
      await toCode();
      now += 60_000;
      wait.elapse();
      await settle(fixture);
      await click('#telegram-sign-in-resend');
      await answer(http.expectOne(RESEND_URL), { kind: 'NoFurtherDelivery' }, 409, WAITING);

      expect(errorText()).toContain('The code you already received stays valid');
      expect(invalid('#telegram-sign-in-code')).toBeNull();
    });
  });

  describe('the delivery of the code', () => {
    it.each([
      ['App', 'The code comes to your Telegram app'],
      ['Sms', 'This time the code comes by SMS.'],
      ['Call', 'This time Telegram sends the code another way'],
    ])('names the delivery %s', async (delivery, sentence) => {
      await toPhone();
      (await requestCode()).flush({ ...STARTED, codeDelivery: delivery });
      await settle(fixture);

      expect(textOf(el('#telegram-sign-in-code-delivery'))).toContain(sentence);
    });
  });

  describe('the number of the code', () => {
    it('names only the last two digits of the number the code was asked for', async () => {
      await toCode();

      expect(textOf(el('#telegram-sign-in-code-number'))).toBe('The code is for the number ending in 67.');
      expect(text()).not.toContain('123 45');
      expect(text()).not.toContain('791234567');
    });

    it('says plainly that no SMS comes and the code is only in the chat "Telegram" when Telegram has no further delivery of an app code', async () => {
      await toCode();
      now += 60_000;
      wait.elapse();
      await settle(fixture);
      await click('#telegram-sign-in-resend');
      await answer(http.expectOne(RESEND_URL), { kind: 'NoFurtherDelivery' }, 409, WAITING);

      expect(errorText()).toContain('no SMS will come');
      expect(errorText()).toContain('in the chat "Telegram"');
      expect(errorText()).toContain('try once more later');
    });

    it('keeps the neutral sentence when the first code did not go to the app', async () => {
      await toPhone();
      (await requestCode()).flush({ ...STARTED, codeDelivery: 'Sms' });
      await settle(fixture);
      now += 60_000;
      wait.elapse();
      await settle(fixture);
      await click('#telegram-sign-in-resend');
      await answer(http.expectOne(RESEND_URL), { kind: 'NoFurtherDelivery' }, 409, WAITING);

      expect(errorText()).toContain('The code you already received stays valid');
      expect(errorText()).not.toContain('no SMS will come');
    });

    it('"Change number" cancels the waiting sign-in once and, for a new account, goes back through the entry, where the api_hash is asked again', async () => {
      await toCode();

      await click('#telegram-sign-in-change-number');

      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
      await settle(fixture);
      expect(has('#telegram-sign-in-api-hash')).toBe(true);
      expect(el<HTMLInputElement>('#telegram-sign-in-api-hash').value).toBe('');
      expect(el<HTMLInputElement>('#telegram-sign-in-api-id').value).toBe('2040');
      expect(textOf(el('#telegram-sign-in-hash-again'))).toContain('api_hash');

      await type('#telegram-sign-in-api-hash', HASH);
      await click('#telegram-sign-in-next');

      expect(el<HTMLInputElement>('#telegram-sign-in-phone').value).toBe(PHONE_TYPED);
      http.expectNone(CANCEL_URL);
    });

    it('"Change number" of a renewal goes straight back to the number', async () => {
      fixture.componentInstance.configure({ mode: 'renew', accountId: 'a-9', displayName: 'Privat' });
      await settle(fixture);
      await type('#telegram-sign-in-phone', PHONE_TYPED);
      await click('#telegram-sign-in-request-code');
      http.expectOne({ method: 'POST', url: RENEW_URL }).flush(STARTED);
      await settle(fixture);

      await click('#telegram-sign-in-change-number');

      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
      await settle(fixture);
      expect(el<HTMLInputElement>('#telegram-sign-in-phone').value).toBe(PHONE_TYPED);
      expect(has('#telegram-sign-in-hash-again')).toBe(false);
    });
  });

  describe('closing', () => {
    it('cancels a waiting sign-in on cancel', async () => {
      await toCode();
      await click('#telegram-sign-in-cancel');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      await expectExactlyOneCancel();
    });

    it('allows being left through allowDismiss on the code screen and cancels the waiting sign-in once (the Esc key itself is pressed in the modal specs at the end of this file)', async () => {
      await toCode();

      expect(fixture.componentInstance.allowDismiss()).toBe(true);
      await expectExactlyOneCancel();
    });

    it('waits for an open start request on cancel, then cancels the sign-in it started and dismisses', async () => {
      await toPhone();
      const request = await requestCode();
      await click('#telegram-sign-in-cancel');

      expect(statusText()).toBe("Waiting for Telegram's answer …");
      expect(activeModal.dismiss).not.toHaveBeenCalled();
      http.expectNone(CANCEL_URL);

      await answer(request, STARTED, 200);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      await expectExactlyOneCancel();
    });

    it('refuses to be left through allowDismiss while the start request is open, then cancels the sign-in it started', async () => {
      await toPhone();
      const request = await requestCode();

      expect(fixture.componentInstance.allowDismiss()).toBe(false);
      await settle(fixture);
      expect(statusText()).toBe("Waiting for Telegram's answer …");
      await answer(request, STARTED, 200);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      await expectExactlyOneCancel();
    });

    it('waits for an open start request that was refused, then dismisses without a cancel', async () => {
      await toPhone();
      const request = await requestCode();
      await click('#telegram-sign-in-cancel');
      await answer(request, { kind: 'TooManyWaiting' }, 429);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expectNoCancelEvenAfterDestroy();
    });

    it('waits for an open start that signed in at once, then closes with the created account', async () => {
      await toPhone();
      const request = await requestCode();
      await click('#telegram-sign-in-cancel');
      await answer(request, CREATED, 201);

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'a-1', renewed: false, displayName: 'Mein Telegram' });
      expectNoCancelEvenAfterDestroy();
    });

    it('waits for an open start request when the page ends, then cancels the sign-in it started', async () => {
      await toPhone();
      const request = await requestCode();
      page.end();
      await settle(fixture);
      expect(activeModal.dismiss).not.toHaveBeenCalled();

      await answer(request, STARTED, 200);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      await expectExactlyOneCancel();
    });

    it('waits for an open code request, then closes with the created account and cancels nothing', async () => {
      await toCode();
      const request = await sendCode();
      expect(fixture.componentInstance.allowDismiss()).toBe(false);
      await settle(fixture);
      expect(statusText()).toBe("Waiting for Telegram's answer …");

      await answer(request, CREATED, 201, ENDED);

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'a-1', renewed: false, displayName: 'Mein Telegram' });
      expectNoCancelEvenAfterDestroy();
    });

    it('waits for an open code request that was refused, then cancels and dismisses', async () => {
      await toCode();
      const request = await sendCode();
      await click('#telegram-sign-in-cancel');
      http.expectNone(CANCEL_URL);
      await answer(request, { kind: 'CodeInvalid' }, 422, WAITING);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      await expectExactlyOneCancel();
    });

    it('cancels when the page behind the dialog ends', async () => {
      await toCode();
      page.end();
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      await expectExactlyOneCancel();
    });

    it('waits for an open code request when the page ends, then closes with the account and reads no list of the ended page', async () => {
      await toCode();
      const request = await sendCode();
      page.end();
      await settle(fixture);
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(activeModal.dismiss).not.toHaveBeenCalled();

      expect(() => request.flush(CREATED, { status: 201, statusText: 'Created', headers: ENDED })).not.toThrow();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'a-1', renewed: false, displayName: 'Mein Telegram' });
      http.expectNone({ method: 'GET', url: LIST_URL });
      expectNoCancelEvenAfterDestroy();
    });

    it('waits for an open code request when the page ends, then cancels a refused sign-in and dismisses', async () => {
      await toCode();
      const request = await sendCode();
      page.end();
      await settle(fixture);
      await answer(request, { kind: 'CodeInvalid' }, 422, WAITING);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      await expectExactlyOneCancel();
    });

    it('waits for an open code request whose answer ended the sign-in, then dismisses without a cancel', async () => {
      await toCode();
      const request = await sendCode();
      await click('#telegram-sign-in-cancel');
      await answer(request, { kind: 'CodeInvalid' }, 422, ENDED);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expectNoCancelEvenAfterDestroy();
    });

    it('sends exactly one cancel when the unclear screen is closed', async () => {
      await toCode();
      (await sendCode()).error(new ProgressEvent('error'));
      await settle(fixture);
      await click('#telegram-sign-in-close');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      await expectExactlyOneCancel();
    });

    it('sends exactly one cancel when the unclear screen is left through allowDismiss', async () => {
      await toCode();
      (await sendCode()).error(new ProgressEvent('error'));
      await settle(fixture);

      expect(fixture.componentInstance.allowDismiss()).toBe(true);
      await expectExactlyOneCancel();
    });

    it('sends no cancel when a final screen is closed after the API ended the sign-in', async () => {
      await toCode();
      await answer(await sendCode(), { kind: 'AccountAlreadyExists' }, 422, ENDED);
      expect(errorText()).toContain('already connected in Distill');
      await click('#telegram-sign-in-close');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expectNoCancelEvenAfterDestroy();
    });

    it('cancels once when a final answer left the sign-in waiting, and not again on close', async () => {
      await toCode();
      await answer(await sendCode(), { kind: 'AccountAlreadyExists' }, 422, WAITING);
      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
      await click('#telegram-sign-in-close');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expectNoCancelEvenAfterDestroy();
    });

    it('changes nothing when the list is reloaded underneath', async () => {
      await toCode();
      TestBed.inject(MailboxesPageService).load();
      answerList();
      await settle(fixture);

      expect(has('#telegram-sign-in-code')).toBe(true);
      expect(activeModal.dismiss).not.toHaveBeenCalled();
      http.expectNone(CANCEL_URL);
    });

    it('closes without a text when the session ended (401)', async () => {
      await toCode();
      await answer(await sendCode(), null, 401);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expectNoCancelEvenAfterDestroy();
    });

    it('sends nothing when it is closed before the code was requested', async () => {
      await toPhone();
      await click('#telegram-sign-in-cancel');

      http.expectNone(START_URL);
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expectNoCancelEvenAfterDestroy();
    });
  });

  describe('secrets', () => {
    it('never puts the api_hash, the number, the code or the password into storage, a log, a URL or the markup or text of the page, on the screen where it was typed', async () => {
      const stored = vi.spyOn(Storage.prototype, 'setItem');
      const logged = [vi.spyOn(console, 'log'), vi.spyOn(console, 'info'), vi.spyOn(console, 'warn'), vi.spyOn(console, 'error'), vi.spyOn(console, 'debug')];
      const secrets = [HASH, PHONE_SENT, PHONE_TYPED, CODE, PASSWORD];
      const expectPageWithoutSecrets = (screen: string): void => {
        const markup = host.innerHTML;
        const shown = textOf(host);
        for (const secret of secrets) {
          expect(markup, `markup of the ${screen} screen`).not.toContain(secret);
          expect(shown, `text of the ${screen} screen`).not.toContain(secret);
        }
      };

      await openNew();
      await click('#telegram-sign-in-understood');
      await click('#telegram-sign-in-next');
      await click('#telegram-sign-in-next');
      await type('#telegram-sign-in-api-id', '2040');
      await type('#telegram-sign-in-api-hash', HASH);
      await type('#telegram-sign-in-name', 'Mein Telegram');
      expect(el<HTMLInputElement>('#telegram-sign-in-api-hash').value).toBe(HASH);
      expectPageWithoutSecrets('entry');

      await click('#telegram-sign-in-next');
      await type('#telegram-sign-in-phone', PHONE_TYPED);
      expect(el<HTMLInputElement>('#telegram-sign-in-phone').value).toBe(PHONE_TYPED);
      expectPageWithoutSecrets('phone');

      await click('#telegram-sign-in-request-code');
      http.expectOne({ method: 'POST', url: START_URL }).flush(STARTED);
      await settle(fixture);
      await type('#telegram-sign-in-code', CODE);
      expect(el<HTMLInputElement>('#telegram-sign-in-code').value).toBe(CODE);
      expectPageWithoutSecrets('code');

      await click('#telegram-sign-in-submit-code');
      const codeRequest = http.expectOne({ method: 'POST', url: CODE_URL });
      await answer(codeRequest, { next: 'Password' }, 202, WAITING);
      await type('#telegram-sign-in-password', PASSWORD);
      expect(el<HTMLInputElement>('#telegram-sign-in-password').value).toBe(PASSWORD);
      expectPageWithoutSecrets('password');

      await click('#telegram-sign-in-submit-password');
      await answer(http.expectOne(PASSWORD_URL), { kind: 'PasswordInvalid' }, 422, WAITING);
      expectPageWithoutSecrets('wrong password');

      const calls = [...stored.mock.calls, ...logged.flatMap((spy) => spy.mock.calls)].map((call) => JSON.stringify(call));
      for (const secret of secrets) {
        expect(calls.join('\n')).not.toContain(secret);
      }
      expect(codeRequest.request.urlWithParams).not.toContain(CODE);
    });

    describe('when the dialog closes', () => {
      const secretsOf = (): string[] => {
        const dialog = fixture.componentInstance;
        return [dialog.apiHash(), dialog.phone(), dialog.code(), dialog.password()];
      };

      it('empties the api_hash and the number when it is closed from the phone screen, where the api_hash is still set', async () => {
        await toPhone();
        await type('#telegram-sign-in-phone', PHONE_TYPED);
        expect(secretsOf()).toEqual([HASH, PHONE_TYPED, '', '']);

        await click('#telegram-sign-in-cancel');

        expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
        expect(secretsOf()).toEqual(['', '', '', '']);
        http.expectNone(START_URL);
      });

      it('empties a code that is typed but not sent when it is closed from the code screen', async () => {
        await toCode();
        await type('#telegram-sign-in-code', CODE);
        expect(secretsOf()).toEqual(['', PHONE_TYPED, CODE, '']);

        await click('#telegram-sign-in-cancel');
        http.expectOne(CANCEL_URL).flush(null, NO_CONTENT);

        expect(secretsOf()).toEqual(['', '', '', '']);
      });

      it('empties a password that is typed but not sent when it is closed from the password screen', async () => {
        await toCode();
        await answer(await sendCode(), { next: 'Password' }, 202, WAITING);
        await type('#telegram-sign-in-password', PASSWORD);
        expect(secretsOf()).toEqual(['', PHONE_TYPED, '', PASSWORD]);

        await click('#telegram-sign-in-cancel');
        http.expectOne(CANCEL_URL).flush(null, NO_CONTENT);

        expect(secretsOf()).toEqual(['', '', '', '']);
      });
    });
  });

  it('has a status region and an alert region from the start', async () => {
    await openNew();

    expect(el('#telegram-sign-in-status').getAttribute('aria-live')).toBe('polite');
    expect(el('#telegram-sign-in-error').getAttribute('role')).toBe('alert');
  });
});

@Component({
  selector: 'app-test-telegram-opener',
  template: '<button type="button" id="test-opener">Add</button>',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class TestOpenerComponent {
  readonly modal = inject(NgbModal);
  readonly injector = inject(Injector);
}

describe('TelegramSignInDialogComponent in a real dialog', () => {
  let fixture: ComponentFixture<TestOpenerComponent>;
  let http: HttpTestingController;

  beforeEach(() => {
    const wait = new ManualWait();
    TestBed.configureTestingModule({
      imports: [TestOpenerComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        noAnimationProvider,
        new EndablePage().provider,
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => NOW_MS },
        englishTranslation(),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(TestOpenerComponent);
    fixture.detectChanges();
  });

  afterEach(() => {
    TestBed.inject(NgbModal).dismissAll();
    http.match({ method: 'GET', url: LIST_URL }).forEach((request) => request.flush([]));
    http.verify({ ignoreCancelled: true });
    TestBed.resetTestingModule();
  });

  const open = async (request: TelegramSignInDialogRequest): Promise<NgbModalRef> => {
    const opener = fixture.componentInstance;
    const ref = openGuardedDialog(opener.modal, TelegramSignInDialogComponent, {
      injector: opener.injector,
      titleId: 'telegram-sign-in-title',
      size: 'lg',
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
      canLeave: (signIn) => signIn.allowDismiss(),
      configure: (signIn) => signIn.configure(request),
    });
    ref.result.catch(() => undefined);
    await renderAll(fixture);
    return ref;
  };
  const clickInModal = async (selector: string): Promise<void> => {
    inModal<HTMLButtonElement>(selector).click();
    await renderAll(fixture);
  };
  const typeInModal = async (selector: string, value: string): Promise<void> => {
    typeInto(inModal<HTMLInputElement>(selector), value);
    await renderAll(fixture);
  };

  it('is named by its title, waits on Esc while the code is requested, then cancels, closes and gives the focus back', async () => {
    const opener = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('#test-opener');
    opener?.focus();
    await open({ mode: 'new' });

    expect(modalAccessibleName()).toBe('Connect Telegram');
    await clickInModal('#telegram-sign-in-understood');
    await clickInModal('#telegram-sign-in-next');
    await clickInModal('#telegram-sign-in-next');
    await typeInModal('#telegram-sign-in-api-id', '2040');
    await typeInModal('#telegram-sign-in-api-hash', HASH);
    await clickInModal('#telegram-sign-in-next');
    await typeInModal('#telegram-sign-in-phone', PHONE_TYPED);
    await clickInModal('#telegram-sign-in-request-code');
    const start = http.expectOne({ method: 'POST', url: START_URL });

    await pressEscapeInModal(fixture);
    expect(modalIsOpen()).toBe(true);
    expect(textOf(inModal('#telegram-sign-in-status'))).toBe("Waiting for Telegram's answer …");
    http.expectNone(CANCEL_URL);

    start.flush(STARTED);
    await renderAll(fixture);
    await nextFrame();
    await renderAll(fixture);

    http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
    expect(modalIsOpen()).toBe(false);
    expect(document.activeElement).toBe(opener);
    http.expectNone(CANCEL_URL);
  });

  it('ends a waiting sign-in exactly once when a real Escape key is pressed on the code screen, and closes the dialog', async () => {
    await open({ mode: 'new' });
    await clickInModal('#telegram-sign-in-understood');
    await clickInModal('#telegram-sign-in-next');
    await clickInModal('#telegram-sign-in-next');
    await typeInModal('#telegram-sign-in-api-id', '2040');
    await typeInModal('#telegram-sign-in-api-hash', HASH);
    await clickInModal('#telegram-sign-in-next');
    await typeInModal('#telegram-sign-in-phone', PHONE_TYPED);
    await clickInModal('#telegram-sign-in-request-code');
    http.expectOne({ method: 'POST', url: START_URL }).flush(STARTED);
    await renderAll(fixture);
    expect(inModal('#telegram-sign-in-code')).not.toBeNull();
    http.expectNone(CANCEL_URL);

    await pressEscapeInModal(fixture);

    http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, NO_CONTENT);
    await renderAll(fixture);
    expect(modalIsOpen()).toBe(false);
    http.expectNone(CANCEL_URL);
  });

  it('has the phone field focused when a renewal opens, by the dialog service and not by the focus code of the component', async () => {
    await open({ mode: 'renew', accountId: 'a-9', displayName: 'Privat' });
    await nextFrame();
    await renderAll(fixture);

    expect(modalAccessibleName()).toBe('Sign in to Telegram again: Privat');
    expect((document.activeElement as HTMLElement | null)?.id).toBe('telegram-sign-in-phone');
  });
});
