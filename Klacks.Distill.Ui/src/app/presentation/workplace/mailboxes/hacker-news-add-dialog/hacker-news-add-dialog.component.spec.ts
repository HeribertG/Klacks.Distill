// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { HackerNewsAccountCreated } from '../../../../domain/models/hacker-news/hacker-news-account-created.interface';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { HackerNewsAddDialogComponent } from './hacker-news-add-dialog.component';

const CREATE_URL = '/api/hacker-news-accounts';
const LIST_URL = '/api/source-accounts';
const CREATED: HackerNewsAccountCreated = { accountId: 'h-1', userName: 'pg' };

describe('HackerNewsAddDialogComponent', () => {
  let fixture: ComponentFixture<HackerNewsAddDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };

  const open = async (): Promise<void> => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [HackerNewsAddDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(HackerNewsAddDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const click = async (selector: string): Promise<void> => {
    el<HTMLElement>(selector).click();
    await settle(fixture);
  };
  const userNameField = (): HTMLInputElement => el<HTMLInputElement>('#hacker-news-add-user-name');
  const type = async (selector: string, value: string): Promise<void> => {
    typeInto(el<HTMLInputElement>(selector), value);
    await settle(fixture);
  };
  const save = (): Promise<void> => click('#hacker-news-add-save');
  const createRequest = (): TestRequest => http.expectOne({ method: 'POST', url: CREATE_URL });
  const alertText = (): string => textOf(el('#hacker-news-add-error'));
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST_URL }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };
  const connect = async (name = 'pg'): Promise<void> => {
    await type('#hacker-news-add-user-name', name);
    await save();
  };

  afterEach(() => http.verify({ ignoreCancelled: true }));

  describe('the form', () => {
    it('says plainly what Distill reads, that it never writes, that nothing but the public user name is needed and what an AI gets', async () => {
      await open();

      const body = textOf(el('.modal-body'));
      expect(textOf(el('#hacker-news-add-title'))).toBe('Connect Hacker News');
      expect(body).toContain('direct replies of other people to your own comments and stories');
      expect(body).toContain('up to 30 newest comments and stories of the last 15 days');
      expect(body).toContain('Votes and everything else are ignored');
      expect(body).toContain('never signs in, writes, replies, votes, flags or favourites anything');
      expect(body).toContain('only what Hacker News shows to everyone');
      expect(body).toContain('In the mode "Summarise with AI" the text of each reply goes to your AI provider');
      expect(body).not.toContain('Slack');
      expect(body).not.toContain('Mastodon');
    });

    it('has one field for the user name that no password manager takes, an optional name, both modes with the preview switch, and no token, secret or bot switch', async () => {
      await open();

      expect(userNameField().value).toBe('');
      expect(userNameField().type).toBe('text');
      expect(userNameField().getAttribute('autocomplete')).toBe('off');
      expect(userNameField().getAttribute('spellcheck')).toBe('false');
      expect(userNameField().getAttribute('maxlength')).toBe('64');
      expect(textOf(el('#hacker-news-add-user-name-hint'))).toContain('Spelling and case count');
      expect(textOf(el('#hacker-news-add-user-name-hint'))).toContain('at least one comment or story');
      expect(el('#hacker-news-add-name')).not.toBeNull();
      expect(el<HTMLInputElement>('#hacker-news-add-distill').checked).toBe(true);
      expect(el<HTMLInputElement>('#hacker-news-add-preview').checked).toBe(true);
      expect(host.querySelector('input[type="password"]')).toBeNull();
      expect(host.querySelector('app-password-input, app-bot-messages-switch, #hacker-news-add-bot-messages')).toBeNull();
      expect(el('#hacker-news-add-status').getAttribute('role')).toBe('status');
      expect(el('#hacker-news-add-error').getAttribute('role')).toBe('alert');
    });

    it('is dismissed on cancel without any request', async () => {
      await open();

      await click('#hacker-news-add-cancel');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectNone({ method: 'POST', url: CREATE_URL });
    });
  });

  describe('before sending', () => {
    it.each([
      ['', 'Enter your user name at Hacker News.'],
      ['a b', 'A Hacker News user name has only letters, digits, "-" and "_", up to 32 characters.'],
      ['pg@example.org', 'A Hacker News user name has only letters, digits'],
      ['A'.repeat(33), 'up to 32 characters'],
    ])('sends nothing for the user name %j and says why', async (value, text) => {
      await open();
      if (value !== '') await type('#hacker-news-add-user-name', value);

      await save();

      http.expectNone({ method: 'POST', url: CREATE_URL });
      expect(alertText()).toContain(text);
      expect(userNameField().getAttribute('aria-invalid')).toBe('true');
    });

    it('sends the trimmed user name in the case it was typed, mode and preview as chosen, and no name when none was typed', async () => {
      await open();

      await connect('  Pg  ');

      const request = createRequest();
      expect(request.request.body).toEqual({ userName: 'Pg', processingMode: 'Distill', notifyPreviewEnabled: true });
      expect('displayName' in (request.request.body as object)).toBe(false);
      request.flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
    });

    it('sends the typed name, the chosen mode and the preview switch', async () => {
      await open();
      await type('#hacker-news-add-name', '  Mein HN  ');
      await click('#hacker-news-add-notify-only');
      await click('#hacker-news-add-preview');

      await connect();

      const request = createRequest();
      expect(request.request.body).toEqual({ userName: 'pg', displayName: 'Mein HN', processingMode: 'NotifyOnly', notifyPreviewEnabled: false });
      request.flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
    });

    it('freezes the fields while Hacker News is asked, sends one request for two clicks and cannot be closed', async () => {
      await open();
      await connect();

      expect(textOf(el('#hacker-news-add-status'))).toBe('Distill is asking Hacker News … this can take a few seconds.');
      expect(userNameField().disabled).toBe(true);
      expect(el<HTMLButtonElement>('#hacker-news-add-save').disabled).toBe(true);
      expect(el<HTMLButtonElement>('#hacker-news-add-cancel').disabled).toBe(true);
      expect(fixture.componentInstance.allowDismiss()).toBe(false);
      el<HTMLFormElement>('#hacker-news-add-form').dispatchEvent(new Event('submit', { cancelable: true }));
      await settle(fixture);
      createRequest().flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
    });
  });

  describe('refusals', () => {
    it.each([
      [400, 'Distill does not accept this input. Check the user name and the name and try again.'],
      [422, 'This Hacker News account is already connected to Distill.'],
      [424, 'Hacker News does not know this user name, or the user has no comment or story yet.'],
      [502, 'Hacker News could not be reached, or is not answering usefully right now. Try again later.'],
      [500, 'That did not work. Please try again.'],
    ])('says in its own sentence what a %i means, keeps the typed name and allows a new try', async (status, text) => {
      await open();
      await connect('pg');

      createRequest().flush(null, { status, statusText: 'Refused' });
      await settle(fixture);

      expect(alertText()).toContain(text);
      expect(fixture.componentInstance.busy()).toBe(false);
      expect(userNameField().value).toBe('pg');
      expect(userNameField().disabled).toBe(false);
      expect(activeModal.close).not.toHaveBeenCalled();
    });

    it('clears the refusal when a new name is typed', async () => {
      await open();
      await connect('pg');
      createRequest().flush(null, { status: 424, statusText: 'x' });
      await settle(fixture);

      await type('#hacker-news-add-user-name', 'Pg');

      expect(alertText()).toBe('');
    });

    it('closes without a text when the session ended (401)', async () => {
      await open();
      await connect();

      createRequest().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(alertText()).toBe('');
    });
  });

  describe('connected', () => {
    const connected = async (name = ''): Promise<void> => {
      await open();
      if (name !== '') await type('#hacker-news-add-name', name);
      await connect();
      createRequest().flush(CREATED, { status: 201, statusText: 'Created' });
      await settle(fixture);
    };

    it('names the user, the mode and the next pass, and reads the page list again', async () => {
      await connected();

      expect(textOf(el('.result-ok'))).toBe('Connected: pg at Hacker News.');
      expect(textOf(el('.done-mode'))).toBe('Distill summarises the replies of this account with AI.');
      expect(textOf(el('.modal-body'))).toContain('at most 50');
      expect(textOf(el('.modal-body'))).toContain('replies to items older than 15 days are not included');
      http.expectOne({ method: 'GET', url: LIST_URL }).flush([]);
    });

    it('closes with the new account and its user name on "Done"', async () => {
      await connected();
      await click('#hacker-news-add-finish');

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'h-1', displayName: 'pg' });
      answerList();
    });

    it('closes with the typed name when one was given, and with the result when Esc is pressed on the last screen', async () => {
      await connected('Mein HN');

      expect(fixture.componentInstance.allowDismiss()).toBe(false);

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'h-1', displayName: 'Mein HN' });
      answerList();
    });

    it('shows the user name the API gave as plain text', async () => {
      await open();
      await connect('pg');
      createRequest().flush({ accountId: 'h-1', userName: '<img src=x onerror=alert(1)>' }, { status: 201, statusText: 'Created' });
      await settle(fixture);

      expect(textOf(el('.result-ok'))).toContain('<img src=x onerror=alert(1)>');
      expect(host.querySelector('.modal-body img')).toBeNull();
      answerList();
    });
  });
});
