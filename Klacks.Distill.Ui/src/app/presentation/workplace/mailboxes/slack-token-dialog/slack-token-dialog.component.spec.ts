// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../../testing/username-hint.testing';
import { ToastService } from '../../../toast/toast.service';
import { SlackTokenDialogComponent } from './slack-token-dialog.component';

const PUT = '/api/slack-accounts/s-1/token';
const LIST = '/api/source-accounts';
const TOKEN = 'xoxp-1111-2222-3333-secret';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('SlackTokenDialogComponent', () => {
  let fixture: ComponentFixture<SlackTokenDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let page: MailboxesPageService;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let busyWhenLeaving: boolean | null;

  const open = async (displayName = 'Team Muster'): Promise<void> => {
    busyWhenLeaving = null;
    const leave = (): void => {
      busyWhenLeaving = fixture.componentInstance.busy();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [SlackTokenDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    page = TestBed.inject(MailboxesPageService);
    fixture = TestBed.createComponent(SlackTokenDialogComponent);
    fixture.componentInstance.configure({ accountId: 's-1', displayName });
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const field = (): HTMLInputElement => el<HTMLInputElement>('#slack-token-input');
  const typeToken = async (value: string = TOKEN): Promise<void> => {
    typeInto(field(), value);
    await settle(fixture);
  };
  const submit = async (): Promise<void> => {
    el<HTMLButtonElement>('#slack-token-submit').click();
    await settle(fixture);
  };
  const put = (): TestRequest => http.expectOne({ method: 'PUT', url: PUT });
  const alertText = (): string => textOf(el('#slack-token-error'));
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);
  const expectEmptyToken = (): void => {
    expect(field().value).toBe('');
    expect(fixture.componentInstance.token()).toBe('');
    expect(host.innerHTML).not.toContain(TOKEN);
  };

  afterEach(() => http.verify({ ignoreCancelled: true }));

  describe('opening', () => {
    it('names the account as plain text and says where the key is and what to do when the app was removed', async () => {
      await open('<b>Team</b>');

      expect(textOf(el('.modal-title'))).toBe('Renew the key of "<b>Team</b>"');
      expect(el('.modal-title b')).toBeNull();
      expect(textOf(host)).toContain('"Distill (nur lesen)"');
      expect(textOf(host)).toContain('the key that starts with "xoxp-"');
      expect(textOf(host)).toContain('It must belong to the same workspace and to you.');
      expect(textOf(host)).toContain('If you removed the app at Slack, create and install it again first');
    });

    it('has an empty secret field that no password manager, spell checker or autocorrect takes', async () => {
      await open();

      expect(field().value).toBe('');
      expect(field().type).toBe('password');
      expect(field().getAttribute('autocomplete')).toBe('new-password');
      expect(field().getAttribute('spellcheck')).toBe('false');
      expect(field().getAttribute('autocapitalize')).toBe('off');
      expect(field().getAttribute('maxlength')).toBe('800');
      expect(field().hasAttribute('ngbautofocus')).toBe(true);
      expect(el('#slack-token-input-toggle').getAttribute('aria-label')).toBe('Show key');
      expectPasswordManagerOptOut(host, true);
      expectUsernameHint(host, 'slack-token:Team Muster');
    });

    it('has a status region and an alert region from the start', async () => {
      await open();

      expect(host.querySelector('#slack-token-status[role="status"][aria-live="polite"]')).not.toBeNull();
      expect(host.querySelector('#slack-token-error[role="alert"][aria-live="assertive"]')).not.toBeNull();
    });
  });

  describe('checks before sending', () => {
    it('sends nothing for an empty key', async () => {
      await open();

      await submit();

      http.expectNone({ method: 'PUT', url: PUT });
      expect(alertText()).toBe('Paste the key.');
    });

    it('never sends a key that is not a user token, does not repeat it, and empties the field', async () => {
      await open();
      await typeToken('xapp-1-2-3');

      await submit();

      http.expectNone({ method: 'PUT', url: PUT });
      expect(alertText()).toContain('This is not a user key.');
      expect(alertText()).not.toContain('xapp-1-2-3');
      expectEmptyToken();
    });
  });

  describe('a key with hidden characters', () => {
    it('is never sent, says to copy it again, never repeats it, and the field is emptied', async () => {
      await open();
      await typeToken('xoxp-1111-2222\t3333-secret');

      await submit();

      http.expectNone({ method: 'PUT', url: PUT });
      expect(alertText()).toBe('The key contains spaces, line breaks or invisible characters. Copy it again from Slack.');
      expect(alertText()).not.toContain('3333-secret');
      expect(fixture.componentInstance.token()).toBe('');
    });
  });

  describe('saving', () => {
    it('empties the field before the answer, says that it checks, cannot be left, and sends the trimmed key as the only field', async () => {
      await open();
      await typeToken(` ${TOKEN} `);

      await submit();

      expectEmptyToken();
      expect(textOf(el('#slack-token-status'))).toBe('Distill is checking the key at Slack … this can take a few seconds.');
      expect(el<HTMLButtonElement>('#slack-token-submit').disabled).toBe(true);
      expect(el<HTMLButtonElement>('#slack-token-cancel').disabled).toBe(true);
      expect(fixture.componentInstance.busy()).toBe(true);
      const request = put();
      expect(request.request.body).toEqual({ userToken: TOKEN });
      request.flush(null, NO_CONTENT);
      answerList();
    });

    it('freezes the key field while the key is checked, forgets a key typed meanwhile, and hides the key again after the answer', async () => {
      await open();
      await typeToken();
      el<HTMLButtonElement>('#slack-token-input-toggle').click();
      await settle(fixture);
      expect(field().type).toBe('text');

      await submit();
      expect(field().disabled).toBe(true);
      fixture.componentInstance.token.set('xoxp-typed-meanwhile');
      put().flush(null, { status: 424, statusText: 'Failed Dependency' });
      answerList();
      await settle(fixture);

      expect(field().disabled).toBe(false);
      expect(field().type).toBe('password');
      expect(fixture.componentInstance.token()).toBe('');
      expect(host.innerHTML).not.toContain('xoxp-typed-meanwhile');
    });

    it('ignores a second send by the form (Enter) while the key is checked, also with a key typed again', async () => {
      await open();
      await typeToken();
      await submit();

      fixture.componentInstance.token.set('xapp-typed-again');
      el<HTMLFormElement>('form').dispatchEvent(new Event('submit', { cancelable: true }));
      await settle(fixture);

      expect(alertText()).toBe('');
      expect(fixture.componentInstance.busy()).toBe(true);
      const requests = http.match({ method: 'PUT', url: PUT });
      expect(requests.length).toBe(1);
      requests[0].flush(null, NO_CONTENT);
      answerList();
    });

    it('sends only one request when the button is pressed twice', async () => {
      await open();
      await typeToken();

      await submit();
      await submit();

      const requests = http.match({ method: 'PUT', url: PUT });
      expect(requests.length).toBe(1);
      requests[0].flush(null, NO_CONTENT);
      answerList();
    });

    it('says in a toast that the key is stored, closes, and the page reads its list again', async () => {
      await open();
      await typeToken();

      await submit();
      fixture.componentInstance.token.set('xoxp-typed-meanwhile');
      put().flush(null, NO_CONTENT);
      http.expectOne({ method: 'GET', url: LIST }).flush([]);
      await settle(fixture);

      expect(fixture.componentInstance.token()).toBe('');
      expect(toastTexts()).toEqual(['The new key for "Team Muster" is stored. Distill is now checking the connection.']);
      expect(activeModal.close).toHaveBeenCalledWith(true);
      expect(busyWhenLeaving).toBe(false);
      expect(fixture.componentInstance.token()).toBe('');
      expect(toastTexts().join(' ')).not.toContain(TOKEN);
    });

    it('says that the key belongs to another workspace or person, without any id, and changes nothing', async () => {
      await open();
      await typeToken();

      await submit();
      put().flush(null, { status: 422, statusText: 'Unprocessable Entity' });
      await settle(fixture);

      expect(alertText()).toBe(
        'This key belongs to another workspace or another person. Nothing was changed. Use the key of the app in exactly this workspace, installed by you.',
      );
      expect(activeModal.close).not.toHaveBeenCalled();
      expectEmptyToken();
    });

    it.each([
      [400, 'This is not a valid key. Copy it again in full, without spaces or line breaks; it starts with xoxp-.'],
      [409, 'This account is not a Slack account.'],
      [413, 'That is too long for a key.'],
      [424, 'Slack does not accept this key.'],
      [502, 'Slack cannot be reached right now'],
      [500, 'That did not work. Please try again.'],
    ])('says in plain words what the status %i means, without server text, and stays open with an empty field', async (status, text) => {
      await open();
      await typeToken();

      await submit();
      put().flush({ title: 'server text', detail: 'leaked detail' }, { status, statusText: 'Refused' });
      answerList();
      await settle(fixture);

      expect(alertText()).toContain(text);
      expect(alertText()).not.toContain('server text');
      expect(alertText()).not.toContain('leaked detail');
      expectEmptyToken();
      expect(activeModal.close).not.toHaveBeenCalled();
    });

    it('names the known missing permissions of a 412 and the wait of a 429, and the field stays empty', async () => {
      await open();
      await typeToken();
      await submit();
      put().flush({ missingScopes: ['users:read', 'unknown:scope'] }, { status: 412, statusText: 'Precondition Failed' });
      await settle(fixture);
      expect(alertText()).toContain('The app is missing these permissions: users:read.');
      expect(alertText()).not.toContain('unknown:scope');
      expectEmptyToken();

      await typeToken();
      await submit();
      put().flush(null, { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '30' } });
      await settle(fixture);
      expect(alertText()).toBe('Slack is slowing down requests right now. Try again in 30 seconds.');
      expectEmptyToken();

      await typeToken();
      await submit();
      put().flush(null, { status: 429, statusText: 'Too Many Requests' });
      await settle(fixture);
      expect(alertText()).toBe('Slack is slowing down requests right now. Try again later.');
      expectEmptyToken();
    });

    it('says to create the app again when a 412 names no permission it knows', async () => {
      await open();
      await typeToken();

      await submit();
      put().flush({ missingScopes: ['admin:everything'] }, { status: 412, statusText: 'Precondition Failed' });
      await settle(fixture);

      expect(alertText()).toContain('Best create the app again with the current text for Slack');
      expect(alertText()).not.toContain('admin:everything');
    });

    it('says that Distill does not answer when the request gets no answer, and the field stays empty', async () => {
      await open();
      await typeToken();

      await submit();
      put().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(alertText()).toContain('Distill does not answer');
      expectEmptyToken();
    });

    it('closes by itself when the account is gone, because the page says so', async () => {
      await open();
      await typeToken();

      await submit();
      put().flush(null, { status: 404, statusText: 'Not Found' });
      answerList();
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      expect(page.actionErrorKey()).toBe('mailboxes.error.gone');
    });

    it('closes without a text when the session ended (401), and the field is empty', async () => {
      await open();
      await typeToken();

      await submit();
      put().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      expect(alertText()).toBe('');
      expect(fixture.componentInstance.token()).toBe('');
    });
  });

  describe('leaving', () => {
    it('empties the field on cancel and sends nothing', async () => {
      await open();
      await typeToken();

      el<HTMLButtonElement>('#slack-token-cancel').click();
      await settle(fixture);

      expect(fixture.componentInstance.token()).toBe('');
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectNone({ method: 'PUT', url: PUT });
    });

    it('empties the field when the dialog is destroyed', async () => {
      await open();
      await typeToken();

      fixture.destroy();

      expect(fixture.componentInstance.token()).toBe('');
    });

    it('stops the request and keeps the field empty when the dialog is destroyed while the key is checked', async () => {
      await open();
      await typeToken();
      await submit();
      const request = put();

      fixture.destroy();

      expect(request.cancelled).toBe(true);
      expect(fixture.componentInstance.token()).toBe('');
    });
  });
});
