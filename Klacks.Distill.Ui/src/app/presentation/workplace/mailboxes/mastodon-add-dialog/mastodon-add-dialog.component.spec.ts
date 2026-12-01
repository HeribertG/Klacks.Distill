// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { MastodonAccountCreated } from '../../../../domain/models/mastodon/mastodon-account-created.interface';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../../testing/username-hint.testing';
import { MastodonAddDialogComponent } from './mastodon-add-dialog.component';

const CREATE_URL = '/api/mastodon-accounts';
const LIST_URL = '/api/source-accounts';
const TOKEN = 'AbCdEf0123456789secretToken';
const CREATED: MastodonAccountCreated = { accountId: 'm-1', instanceHost: 'mastodon.example', acct: 'anna@mastodon.example', scopesProven: true };

describe('MastodonAddDialogComponent', () => {
  let fixture: ComponentFixture<MastodonAddDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let busyWhenLeaving: boolean | null;

  const open = async (): Promise<void> => {
    busyWhenLeaving = null;
    const leave = (): void => {
      busyWhenLeaving = fixture.componentInstance.busy();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [MastodonAddDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(MastodonAddDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const click = async (selector: string): Promise<void> => {
    el<HTMLButtonElement>(selector).click();
    await settle(fixture);
  };
  const toConnectStep = async (): Promise<void> => {
    await click('#mastodon-add-next');
    await click('#mastodon-add-next');
  };
  const instanceField = (): HTMLInputElement => el<HTMLInputElement>('#mastodon-add-instance');
  const tokenField = (): HTMLInputElement => el<HTMLInputElement>('#mastodon-add-token');
  const typeInstance = async (value: string): Promise<void> => {
    typeInto(instanceField(), value);
    await settle(fixture);
  };
  const typeToken = async (value: string = TOKEN): Promise<void> => {
    typeInto(tokenField(), value);
    await settle(fixture);
  };
  const save = (): Promise<void> => click('#mastodon-add-save');
  const createRequest = (): TestRequest => http.expectOne({ method: 'POST', url: CREATE_URL });
  const alertText = (): string => textOf(el('#mastodon-add-error'));
  const statusText = (): string => textOf(el('#mastodon-add-status'));
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST_URL }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };
  const fillAndSave = async (instance = 'mastodon.example'): Promise<void> => {
    await typeInstance(instance);
    await typeToken();
    await save();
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
    await Promise.resolve();
    await settle(fixture);
  };
  const expectEmptyToken = (): void => {
    expect(tokenField().value).toBe('');
    expect(fixture.componentInstance.token()).toBe('');
    expect(host.innerHTML).not.toContain(TOKEN);
  };

  afterEach(() => http.verify({ ignoreCancelled: true }));

  describe('step 1: what Distill reads', () => {
    it('counts the steps and says plainly what Distill reads, that it never writes or marks anything read, the rights and what is not seen', async () => {
      await open();

      const body = textOf(el('.modal-body'));
      expect(textOf(el('.step-count'))).toBe('Step 1 of 3');
      expect(body).toContain('only what is addressed to you at Mastodon: mentions, replies to your posts and direct messages');
      expect(body).toContain('Likes, boosts, new followers and the posts of the people you follow are ignored');
      expect(body).toContain('never writes, replies, boosts, favourites, follows or deletes anything at Mastodon, and it never marks a notification as read');
      expect(body).toContain('only two reading rights: "read:notifications"');
      expect(body).toContain('"profile"');
      expect(body).toContain('Distill stores it encrypted and never shows it again');
      expect(body).toContain('notifications that your instance filters or drops by your own rules (for example direct messages from strangers) never reach Distill');
      expect(body).toContain('for a post with a content warning only the warning line');
      expect(body).toContain('A direct message at Mastodon is not end-to-end encrypted');
      expect(body).not.toContain('Slack');
    });

    it('goes one step only on a double click of "Next", so no step is skipped', async () => {
      await open();

      el<HTMLButtonElement>('#mastodon-add-next').click();
      el<HTMLButtonElement>('#mastodon-add-next').click();
      await settle(fixture);

      expect(textOf(el('.step-count'))).toBe('Step 2 of 3');
    });

    it('puts the dialog focus on the heading of the first step, has a status and an alert region, and sends no request', async () => {
      await open();

      expect(document.activeElement === el('#mastodon-add-step-heading') || el('#mastodon-add-step-heading').hasAttribute('ngbAutofocus')).toBe(true);
      expect(el('#mastodon-add-status').getAttribute('role')).toBe('status');
      expect(el('#mastodon-add-error').getAttribute('role')).toBe('alert');
      http.expectNone({ method: 'POST', url: CREATE_URL });
    });

    it('is dismissed on cancel without any request', async () => {
      await open();

      await click('#mastodon-add-cancel');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(activeModal.close).not.toHaveBeenCalled();
    });
  });

  describe('step 2: creating the key in the instance', () => {
    it('walks through the steps with the two exact rights, the rights to avoid, the note for servers before 4.3 and the warning not to pass the key on', async () => {
      await open();
      await click('#mastodon-add-next');

      const body = textOf(el('.modal-body'));
      expect(textOf(el('.step-count'))).toBe('Step 2 of 3');
      expect(Array.from(host.querySelectorAll('.scope-name')).map((name) => textOf(name))).toEqual(['read:notifications', 'profile']);
      expect(body).toContain('Choose exactly these two rights and no other');
      expect(body).toContain('no right that starts with "write", "follow", "push" or "admin" may be ticked');
      expect(body).toContain('older than 4.3? It has no right "profile"; take "read:accounts" instead');
      expect(body).toContain('Copy only the access token');
      expect(body).toContain('Do not copy the client key and the client secret');
      expect(textOf(el('.warning'))).toContain('Do not pass the access token on');
      expect(host.querySelectorAll('ol.instructions > li').length).toBe(6);
    });

    it('says "Copied" only after the clipboard took exactly the two names', async () => {
      await open();
      await click('#mastodon-add-next');
      let finish: () => void = () => undefined;
      const writeText = vi.fn(() => new Promise<void>((resolve) => (finish = resolve)));

      await withClipboard({ writeText }, async () => {
        await click('#mastodon-add-copy');
        expect(textOf(el('#mastodon-add-copy-status'))).toBe('');
        finish();
        await flushPromises();
      });

      expect(writeText).toHaveBeenCalledWith('read:notifications profile');
      expect(textOf(el('#mastodon-add-copy-status'))).toBe('Copied');
    });

    it('says to type the names by hand when the clipboard refuses or is missing, and never says "Copied"', async () => {
      await open();
      await click('#mastodon-add-next');

      await withClipboard({ writeText: () => Promise.reject(new Error('refused')) }, async () => {
        await click('#mastodon-add-copy');
        await flushPromises();
      });
      expect(textOf(el('#mastodon-add-copy-status'))).toBe('Copying did not work. Type the two names by hand.');

      await click('#mastodon-add-copy');
      expect(textOf(el('#mastodon-add-copy-status'))).toBe('Copying did not work. Type the two names by hand.');
      expect(textOf(el('#mastodon-add-copy'))).toBe('Copy the two names');
    });

    it('goes back to step 1', async () => {
      await open();
      await click('#mastodon-add-next');

      await click('#mastodon-add-back');

      expect(textOf(el('.step-count'))).toBe('Step 1 of 3');
    });
  });

  describe('step 3: connecting', () => {
    it('has an instance field, a secret field of at most 200 characters that no password manager takes, and an optional name', async () => {
      await open();
      await toConnectStep();

      expect(textOf(el('.step-count'))).toBe('Step 3 of 3');
      expect(instanceField().value).toBe('');
      expect(instanceField().getAttribute('autocomplete')).toBe('off');
      expect(instanceField().getAttribute('spellcheck')).toBe('false');
      expect(instanceField().getAttribute('placeholder')).toBe('mastodon.example');
      expect(instanceField().getAttribute('maxlength')).toBe('300');
      expect(tokenField().value).toBe('');
      expect(tokenField().type).toBe('password');
      expect(tokenField().getAttribute('autocomplete')).toBe('new-password');
      expect(tokenField().getAttribute('maxlength')).toBe('200');
      expect(el('#mastodon-add-token-toggle').getAttribute('aria-label')).toBe('Show access token');
      expect(textOf(el('#mastodon-add-instance-hint'))).toContain('no port, no path');
      expectPasswordManagerOptOut(host, true);
      expectUsernameHint(host, 'mastodon-token:');
      expect(el('#mastodon-add-name')).not.toBeNull();
    });

    it('never gives the hidden identity the name of the Distill owner', async () => {
      await open();
      await toConnectStep();
      typeInto(el<HTMLInputElement>('#mastodon-add-name'), 'owner');
      await settle(fixture);

      expectUsernameHint(host, 'mastodon-token:owner');
    });

    it('offers both modes with the Mastodon sentence and the bot switch with Mastodon words, on by default', async () => {
      await open();
      await toConnectStep();

      expect(el<HTMLInputElement>('#mastodon-add-distill').checked).toBe(true);
      expect(textOf(el('#mastodon-add-distill-hint'))).toContain('gets only the one message, without earlier ones');
      expect(textOf(el('#mastodon-add-distill-hint'))).not.toContain('Slack');
      expect(el<HTMLInputElement>('#mastodon-add-bot-messages').checked).toBe(true);
      expect(textOf(el('#mastodon-add-bot-messages-hint'))).toContain('accounts that Mastodon marks as bots');
      expect(el('#mastodon-add-bot-messages-timing')).toBeNull();
    });

    it.each([
      ['', 'Enter the address of your Mastodon instance.'],
      ['http://mastodon.example', 'Only an https address is possible.'],
      ['mastodon.example:8443', 'Distill does not accept a port in the address.'],
      ['https://mastodon.example/web', 'Enter only the name of the instance, without a path'],
      ['192.168.1.10', 'Distill does not accept a number address (IP).'],
      ['localhost', 'A name of one word is not a public instance.'],
      ['mastodon.local', 'are private and are not accepted'],
    ])('sends nothing for the instance %j, says why before sending, and empties the key field', async (instance, text) => {
      await open();
      await toConnectStep();
      await typeInstance(instance);
      await typeToken();

      await save();

      http.expectNone({ method: 'POST', url: CREATE_URL });
      expect(alertText()).toContain(text);
      expect(instanceField().getAttribute('aria-invalid')).toBe('true');
      expect(alertText()).not.toContain(TOKEN);
      expectEmptyToken();
    });

    it('says what is wrong with an instance as soon as the field is left, not for an empty one', async () => {
      await open();
      await toConnectStep();

      instanceField().dispatchEvent(new Event('blur'));
      await settle(fixture);
      expect(alertText()).toBe('');

      await typeInstance('10.0.0.1');
      instanceField().dispatchEvent(new Event('blur'));
      await settle(fixture);
      expect(alertText()).toContain('does not accept a number address');

      await typeInstance('mastodon.example');
      expect(alertText()).toBe('');
    });

    it.each([
      ['', 'Enter the access token.'],
      ['short', 'An access token has 16 to 200 characters.'],
      ['AbCdEf0123456789 AbCdEf0123456789', 'contains a space, a line break or a hidden character'],
    ])('never sends the key %j, says why, never repeats it and empties the field', async (key, text) => {
      await open();
      await toConnectStep();
      await typeInstance('mastodon.example');
      if (key !== '') await typeToken(key);

      await save();

      http.expectNone({ method: 'POST', url: CREATE_URL });
      expect(alertText()).toContain(text);
      if (key !== '') expect(alertText()).not.toContain(key);
      expect(fixture.componentInstance.token()).toBe('');
    });

    it('empties the field before the answer, says that it checks, and sends instance, key, mode and switches without an empty name', async () => {
      await open();
      await toConnectStep();
      await typeInstance('  https://Mastodon.example/  ');
      await typeToken(`  ${TOKEN}  `);

      await save();

      expectEmptyToken();
      expect(statusText()).toBe('Distill is checking the key at your Mastodon instance … this can take a few seconds.');
      const request = createRequest();
      expect(request.request.body).toEqual({
        instance: 'https://Mastodon.example/',
        accessToken: TOKEN,
        processingMode: 'Distill',
        notifyPreviewEnabled: true,
        includeBotMessages: true,
      });
      expect('displayName' in (request.request.body as object)).toBe(false);
      request.flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
    });

    it('sends the typed name, the chosen mode, the preview switch and the bot switch', async () => {
      await open();
      await toConnectStep();
      await typeInstance('mastodon.example');
      typeInto(el<HTMLInputElement>('#mastodon-add-name'), '  Anna privat  ');
      await typeToken();
      await click('#mastodon-add-notify-only');
      await click('#mastodon-add-preview');
      await click('#mastodon-add-bot-messages');

      await save();

      const request = createRequest();
      expect(request.request.body).toEqual({
        instance: 'mastodon.example',
        accessToken: TOKEN,
        displayName: 'Anna privat',
        processingMode: 'NotifyOnly',
        notifyPreviewEnabled: false,
        includeBotMessages: false,
      });
      request.flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
    });

    it('freezes the fields while the key is checked, sends only one request for two clicks, and cannot be closed', async () => {
      await open();
      await toConnectStep();
      await fillAndSave();

      expect(instanceField().disabled).toBe(true);
      expect(tokenField().disabled).toBe(true);
      expect(el<HTMLButtonElement>('#mastodon-add-save').disabled).toBe(true);
      expect(el<HTMLButtonElement>('#mastodon-add-cancel').disabled).toBe(true);
      expect(fixture.componentInstance.allowDismiss()).toBe(false);
      el<HTMLFormElement>('#mastodon-add-form').dispatchEvent(new Event('submit', { cancelable: true }));
      await settle(fixture);
      createRequest().flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
    });

    it.each([
      [400, 'Distill does not accept the instance or the key in this form.'],
      [413, 'The text is too long for an access token.'],
      [422, 'This account at this instance already exists in Distill.'],
      [424, 'Your Mastodon instance does not accept this key.'],
      [502, 'Your Mastodon instance could not be reached or cannot be used'],
      [500, 'That did not work. Please try again.'],
    ])('says in its own sentence what a %i means, and the field stays empty', async (status, text) => {
      await open();
      await toConnectStep();
      await fillAndSave();

      createRequest().flush(null, { status, statusText: 'Refused' });
      await settle(fixture);

      expect(alertText()).toContain(text);
      expectEmptyToken();
      expect(fixture.componentInstance.busy()).toBe(false);
      expect(instanceField().value).toBe('mastodon.example');
    });

    it('names the missing rights and the writable rights of a 412, as plain text', async () => {
      await open();
      await toConnectStep();
      await fillAndSave();

      createRequest().flush({ missingScopes: ['profile'], writableScopes: ['write:statuses', '<b>x</b>'] }, { status: 412, statusText: 'Precondition Failed' });
      await settle(fixture);

      expect(alertText()).toContain('The key is missing these rights: profile.');
      expect(alertText()).toContain('its application may write: write:statuses');
      expect(alertText()).not.toContain('<b>');
      expectEmptyToken();
    });

    it('says how long to wait after a 429 with Retry-After, and "later" without it', async () => {
      await open();
      await toConnectStep();
      await fillAndSave();
      createRequest().flush(null, { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '120' } });
      await settle(fixture);
      expect(alertText()).toContain('Try again in 2 minutes.');

      await typeToken();
      await save();
      createRequest().flush(null, { status: 429, statusText: 'Too Many Requests' });
      await settle(fixture);
      expect(alertText()).toContain('Try again later.');
    });

    it('closes without a text when the session ended (401), is not busy any more, and the field is empty', async () => {
      await open();
      await toConnectStep();
      await fillAndSave();

      createRequest().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      expect(alertText()).toBe('');
      expect(fixture.componentInstance.token()).toBe('');
    });

    it('empties the field on the way back and on cancel', async () => {
      await open();
      await toConnectStep();
      await typeToken();

      await click('#mastodon-add-back');
      expect(fixture.componentInstance.token()).toBe('');
      await toStepConnectAgain();
      await typeToken();
      await click('#mastodon-add-cancel');

      expect(fixture.componentInstance.token()).toBe('');
      http.expectNone({ method: 'POST', url: CREATE_URL });
    });

    it('empties the field when the dialog is destroyed, which is what Esc and the backdrop do', async () => {
      await open();
      await toConnectStep();
      await typeToken();

      fixture.destroy();

      expect(fixture.componentInstance.token()).toBe('');
    });
  });

  describe('connected', () => {
    const connect = async (created: MastodonAccountCreated = CREATED, name = ''): Promise<void> => {
      await open();
      await toConnectStep();
      await typeInstance('mastodon.example');
      if (name !== '') typeInto(el<HTMLInputElement>('#mastodon-add-name'), name);
      await typeToken();
      await save();
      createRequest().flush(created, { status: 201, statusText: 'Created' });
      await settle(fixture);
    };

    it('names the account and the instance, the mode and the next pass, and reads the page list again', async () => {
      await connect();

      expect(textOf(el('.result-ok'))).toBe('Connected: anna@mastodon.example at mastodon.example.');
      expect(textOf(el('.done-mode'))).toBe('Distill summarises the messages of this account with AI.');
      expect(textOf(el('.modal-body'))).toContain('at most 50 messages from the 7 days before connecting');
      expect(host.innerHTML).not.toContain(TOKEN);
      expect(fixture.componentInstance.token()).toBe('');
      http.expectOne({ method: 'GET', url: LIST_URL }).flush([]);
    });

    it('says that the instance proved the rights when scopesProven is true, and shows no warning', async () => {
      await connect({ ...CREATED, scopesProven: true });

      expect(textOf(el('.done-scopes-proven'))).toBe('Your instance reported the rights of the application: all of them only read.');
      expect(el('.done-scopes-unproven')).toBeNull();
      answerList();
    });

    it('says in a warning that Distill never writes but cannot prove that the key may only read when scopesProven is false', async () => {
      await connect({ ...CREATED, scopesProven: false });

      expect(textOf(el('.done-scopes-unproven'))).toContain('Distill never writes, but it cannot prove that this key may only read');
      expect(el('.done-scopes-unproven').getAttribute('role')).toBe('note');
      expect(el('.done-scopes-proven')).toBeNull();
      answerList();
    });

    it('closes with the new account and its account name on "Done"', async () => {
      await connect();
      await click('#mastodon-add-finish');

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'm-1', displayName: 'anna@mastodon.example' });
      answerList();
    });

    it('closes with the typed name when one was given', async () => {
      await connect(CREATED, 'Anna privat');
      await click('#mastodon-add-finish');

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'm-1', displayName: 'Anna privat' });
      answerList();
    });

    it('closes with the result instead of losing it when Esc is pressed on the last screen', async () => {
      await connect();

      expect(fixture.componentInstance.allowDismiss()).toBe(false);

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'm-1', displayName: 'anna@mastodon.example' });
      answerList();
    });

    it('shows the names the instance gave as plain text', async () => {
      await connect({ ...CREATED, acct: '<img src=x onerror=alert(1)>@mastodon.example' });

      expect(textOf(el('.result-ok'))).toContain('<img src=x onerror=alert(1)>@mastodon.example');
      expect(host.querySelector('.modal-body img')).toBeNull();
      answerList();
    });
  });

  async function toStepConnectAgain(): Promise<void> {
    await click('#mastodon-add-next');
  }
});
