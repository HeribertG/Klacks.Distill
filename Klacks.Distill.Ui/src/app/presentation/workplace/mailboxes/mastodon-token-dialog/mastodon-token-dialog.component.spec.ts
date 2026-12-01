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
import { MastodonTokenDialogComponent } from './mastodon-token-dialog.component';

const PUT = '/api/mastodon-accounts/m-1/token';
const LIST = '/api/source-accounts';
const TOKEN = 'AbCdEf0123456789secretToken';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('MastodonTokenDialogComponent', () => {
  let fixture: ComponentFixture<MastodonTokenDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let busyWhenLeaving: boolean | null;

  const open = async (displayName = 'Anna'): Promise<void> => {
    busyWhenLeaving = null;
    const leave = (): void => {
      busyWhenLeaving = fixture.componentInstance.busy();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [MastodonTokenDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(MastodonTokenDialogComponent);
    fixture.componentInstance.configure({ accountId: 'm-1', displayName });
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const field = (): HTMLInputElement => el<HTMLInputElement>('#mastodon-token-input');
  const typeToken = async (value: string = TOKEN): Promise<void> => {
    typeInto(field(), value);
    await settle(fixture);
  };
  const submit = async (): Promise<void> => {
    el<HTMLButtonElement>('#mastodon-token-submit').click();
    await settle(fixture);
  };
  const put = (): TestRequest => http.expectOne({ method: 'PUT', url: PUT });
  const alertText = (): string => textOf(el('#mastodon-token-error'));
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

  it('names the account as plain text, says where the key is and what to do when the application was deleted', async () => {
    await open('<b>Anna</b>');

    expect(textOf(el('.modal-title'))).toBe('New key for "<b>Anna</b>"');
    expect(el('.modal-title b')).toBeNull();
    expect(textOf(el('#mastodon-token-intro'))).toContain('same account at the same instance');
    expect(textOf(host)).toContain('only the rights "read:notifications" and "profile"');
  });

  it('has an empty secret field of at most 200 characters that no password manager, spell checker or autocorrect takes', async () => {
    await open();

    expect(field().value).toBe('');
    expect(field().type).toBe('password');
    expect(field().getAttribute('autocomplete')).toBe('new-password');
    expect(field().getAttribute('maxlength')).toBe('200');
    expect(el('#mastodon-token-input-toggle').getAttribute('aria-label')).toBe('Show access token');
    expectPasswordManagerOptOut(host, true);
    expectUsernameHint(host, 'mastodon-token:Anna');
  });

  it.each([
    ['', 'Enter the access token.'],
    ['short', 'An access token has 16 to 200 characters.'],
    ['AbCdEf0123456789 AbCdEf0123456789', 'contains a space, a line break or a hidden character'],
  ])('never sends the key %j, says why and never repeats it', async (key, text) => {
    await open();
    if (key !== '') await typeToken(key);

    await submit();

    http.expectNone({ method: 'PUT', url: PUT });
    expect(alertText()).toContain(text);
    if (key !== '') expect(alertText()).not.toContain(key);
    expect(fixture.componentInstance.token()).toBe('');
  });

  it('empties the field before the answer, freezes it, sends the trimmed key to the account, and says it checks', async () => {
    await open();
    await typeToken(`  ${TOKEN}  `);

    await submit();

    expectEmptyToken();
    expect(field().disabled).toBe(true);
    expect(textOf(el('#mastodon-token-status'))).toBe('Distill is checking the key at your Mastodon instance … this can take a few seconds.');
    const request = put();
    expect(request.request.body).toEqual({ accessToken: TOKEN });
    request.flush(null, NO_CONTENT);
    answerList();
  });

  it('says in a toast that the key is stored and the connection is checked, and closes with true', async () => {
    await open();
    await typeToken();
    await submit();

    put().flush(null, NO_CONTENT);
    answerList();
    await settle(fixture);

    expect(toastTexts()).toEqual(['The new key for "Anna" is stored. Distill is now checking the connection.']);
    expect(activeModal.close).toHaveBeenCalledWith(true);
    expect(busyWhenLeaving).toBe(false);
  });

  it('ignores a second send while the key is checked', async () => {
    await open();
    await typeToken();
    await submit();

    el<HTMLFormElement>('form').dispatchEvent(new Event('submit', { cancelable: true }));
    await settle(fixture);

    put().flush(null, NO_CONTENT);
    answerList();
  });

  it.each([
    [400, 'Distill does not accept the instance or the key in this form.'],
    [422, 'This key belongs to another account or another instance.'],
    [424, 'Your Mastodon instance does not accept this key.'],
    [409, 'This account does not sign in with a Mastodon key.'],
    [502, 'Your Mastodon instance could not be reached or cannot be used'],
  ])('says in its own sentence what a %i means, keeps the dialog open and the field empty', async (status, text) => {
    await open();
    await typeToken();
    await submit();

    put().flush(null, { status, statusText: 'Refused' });
    await settle(fixture);

    expect(alertText()).toContain(text);
    expect(activeModal.close).not.toHaveBeenCalled();
    expect(activeModal.dismiss).not.toHaveBeenCalled();
    expectEmptyToken();
    answerList();
  });

  it('names the missing and the writable rights of a 412', async () => {
    await open();
    await typeToken();
    await submit();

    put().flush({ missingScopes: ['read:notifications'], writableScopes: ['follow'] }, { status: 412, statusText: 'Precondition Failed' });
    await settle(fixture);

    expect(alertText()).toContain('The key is missing these rights: read:notifications.');
    expect(alertText()).toContain('its application may write: follow');
    answerList();
  });

  it('says how long to wait after a 429', async () => {
    await open();
    await typeToken();
    await submit();

    put().flush(null, { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '30' } });
    await settle(fixture);

    expect(alertText()).toContain('Try again in 30 seconds.');
    answerList();
  });

  it('closes without a text when the account is gone (404)', async () => {
    await open();
    await typeToken();
    await submit();

    put().flush(null, { status: 404, statusText: 'Not Found' });
    await settle(fixture);

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    expect(alertText()).toBe('');
    answerList();
  });

  it('closes without a text when the session ended (401)', async () => {
    await open();
    await typeToken();
    await submit();

    put().flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle(fixture);

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    expect(alertText()).toBe('');
    expect(busyWhenLeaving).toBe(false);
  });

  it('empties the field on cancel and when the dialog is destroyed, and sends nothing', async () => {
    await open();
    await typeToken();

    el<HTMLButtonElement>('#mastodon-token-cancel').click();
    expect(fixture.componentInstance.token()).toBe('');
    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);

    await typeToken();
    fixture.destroy();

    expect(fixture.componentInstance.token()).toBe('');
    http.expectNone({ method: 'PUT', url: PUT });
  });
});
