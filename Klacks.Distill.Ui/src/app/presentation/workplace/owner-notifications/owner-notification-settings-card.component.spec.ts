// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { LanguageService } from '../../../application/preferences/language.service';
import { CLOCK } from '../../../application/polling/clock.token';
import { WAIT } from '../../../application/polling/wait.token';
import { AssistantStreamEvent } from '../../../domain/models/assistant/assistant-stream-event.type';
import { DataAssistantStreamService } from '../../../infrastructure/api/data-assistant-stream.service';
import { OwnerNotificationSettings } from '../../../domain/models/owner-notifications/owner-notification-settings.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { noBotSettings, ownerNotificationSettingsOf } from '../../../testing/owner-notifications.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { OwnerNotificationSettingsCardComponent } from './owner-notification-settings-card.component';

const BASE = '/api/owner-notifications';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const NOW = Date.UTC(2026, 11, 3, 12, 0, 0);
const TOKEN = '123456:AAA-secret-token-value-0123456789abcd';
const NO_MODEL: AssistantStreamEvent = { kind: 'error', code: 'NoModel' };
const START = { deepLink: 'https://t.me/my_distill_bot?start=AbC123', expiresUtc: '2026-12-03T12:10:00Z' };

describe('OwnerNotificationSettingsCardComponent', () => {
  let fixture: ComponentFixture<OwnerNotificationSettingsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let wait: ManualWait;
  let stream: { open: ReturnType<typeof vi.fn> };

  const create = async (settings: OwnerNotificationSettings | null = ownerNotificationSettingsOf()): Promise<void> => {
    wait = new ManualWait();
    stream = {
      open: vi.fn(async function* () {
        yield NO_MODEL;
      }),
    };
    TestBed.configureTestingModule({
      imports: [OwnerNotificationSettingsCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => NOW },
        { provide: DataAssistantStreamService, useValue: stream },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OwnerNotificationSettingsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    const request = http.expectOne(`${BASE}/settings`);
    if (settings === null) request.flush(null, { status: 500, statusText: 'x' });
    else request.flush(settings);
    await settle(fixture);
  };

  const pageLanguage = (): string => TestBed.inject(LanguageService).language();
  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const put = (): TestRequest => http.expectOne((request) => request.url === `${BASE}/settings` && request.method === 'PUT');
  const call = (method: string, path: string): TestRequest => http.expectOne((request) => request.method === method && request.url === `${BASE}/${path}`);

  const answerSave = async (request: TestRequest, next: OwnerNotificationSettings = ownerNotificationSettingsOf()): Promise<void> => {
    request.flush(null, NO_CONTENT);
    await settle(fixture);
    http.expectOne(`${BASE}/settings`).flush(next);
    await settle(fixture);
  };

  afterEach(() => {
    http.verify({ ignoreCancelled: true });
    TestBed.resetTestingModule();
  });

  describe('the card', () => {
    it('has the title, the sentence of the owner and no text button: every command is an icon with a tooltip', async () => {
      await create();

      expect(textOf(host.querySelector('h3#notifications-title'))).toBe('Notifications');
      expect(textOf(field('notifications-rule'))).toBe(
        'Distill never sends anything through your accounts. Its only sending path is its own notification channel to you.',
      );
      const buttons = Array.from(host.querySelectorAll('button:not(.explanation-toggle):not(.explanation-speak)'));
      expect(buttons.length).toBeGreaterThan(0);
      for (const button of buttons) {
        expect(button.getAttribute('title')).toBeTruthy();
        expect(button.getAttribute('aria-label')).toBe(button.getAttribute('title'));
        expect(textOf(button)).toBe('');
      }
      expect(host.querySelector('form, button[type="submit"]')).toBeNull();
    });

    it('shows the switch, the stored address, the quiet hours and the state, and no choice of a language', async () => {
      await create(ownerNotificationSettingsOf({ language: 'fr', lastSentUtc: null }));

      expect(field<HTMLInputElement>('notifications-enabled').checked).toBe(true);
      expect(host.querySelector('select')).toBeNull();
      expect(field<HTMLInputElement>('notifications-link').value).toBe('http://127.0.0.1:5080');
      expect(textOf(field('notifications-quiet'))).toBe(
        'Quiet hours 22:00-07:00 (time zone: Europe/Zurich): what comes up at night arrives in one message in the morning.',
      );
      expect(textOf(field('notifications-status'))).toBe('Ready.');
    });

    it('shows a load error with an icon command to load again', async () => {
      await create(null);

      expect(textOf(field('notifications-load-error'))).toContain('That did not work. Please try again.');
      field('notifications-reload').click();
      http.expectOne(`${BASE}/settings`).flush(ownerNotificationSettingsOf());
      await settle(fixture);

      expect(field('notifications-load-error')).toBeNull();
    });
  });

  describe('the token', () => {
    it('is a password field that does not autofill and is never shown again', async () => {
      await create(noBotSettings());

      const input = field<HTMLInputElement>('notifications-token');
      expect(input.type).toBe('password');
      expect(input.getAttribute('autocomplete')).toBe('off');
      expect(field('notifications-token-stored')).toBeNull();
    });

    it('is sent once in the body of the save with the proposals, the field is cleared and it appears nowhere in the page', async () => {
      await create(noBotSettings());
      const input = field<HTMLInputElement>('notifications-token');
      input.value = `  ${TOKEN}  `;

      field('notifications-token-save').click();
      const request = put();

      expect(request.request.body).toEqual({
        telegramEnabled: false,
        language: pageLanguage(),
        linkBaseUrl: window.location.origin,
        botToken: TOKEN,
      });
      expect(input.value).toBe('');
      expect(JSON.stringify(request.request.urlWithParams)).not.toContain(TOKEN);
      await answerSave(request, ownerNotificationSettingsOf({ paired: false, chatIdEnding: null, pairedUtc: null, channelState: 'NotConfigured' }));
      expect(host.innerHTML).not.toContain(TOKEN);
      expect(textOf(field('notifications-token-stored'))).toBe('A bot token is stored (bot @my_distill_bot).');
      expect(input.value).toBe('');
    });

    it('proposes the address the page is opened at before a bot is stored', async () => {
      await create(noBotSettings());

      expect(field<HTMLInputElement>('notifications-link').value).toBe(window.location.origin);
    });

    it('keeps an address cleared before a bot is stored through the reload', async () => {
      await create(noBotSettings());
      const link = field<HTMLInputElement>('notifications-link');

      link.value = '';
      link.dispatchEvent(new Event('input', { bubbles: true }));
      link.dispatchEvent(new Event('blur'));
      await answerSave(put(), noBotSettings());

      expect(field<HTMLInputElement>('notifications-link').value).toBe('');
    });

    it('sends nothing for an empty field', async () => {
      await create(noBotSettings());

      field('notifications-token-save').click();
      await settle(fixture);

      http.expectNone(`${BASE}/settings`);
    });

    it('shows the refusal of the token and keeps the field empty', async () => {
      await create(noBotSettings());
      field<HTMLInputElement>('notifications-token').value = TOKEN;

      field('notifications-token-save').click();
      put().flush({ errors: { BotToken: ['x'] } }, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(textOf(field('notifications-error'))).toBe('This token was not accepted. Copy it exactly from BotFather.');
      expect(field<HTMLInputElement>('notifications-token').value).toBe('');
    });

    it('says that the bot cannot be asked when the API answers 424', async () => {
      await create(noBotSettings());
      field<HTMLInputElement>('notifications-token').value = TOKEN;

      field('notifications-token-save').click();
      put().flush({ code: 'BotUnreachable' }, { status: 424, statusText: 'Failed Dependency' });
      await settle(fixture);

      expect(textOf(field('notifications-error'))).toBe('Telegram or the bot cannot be reached. Check the token and try again.');
    });

    it('removes the bot with an empty token and keeps the other values', async () => {
      await create();

      field('notifications-bot-remove').click();
      const request = put();

      expect(request.request.body).toEqual({ telegramEnabled: true, language: pageLanguage(), linkBaseUrl: 'http://127.0.0.1:5080', botToken: '' });
      await answerSave(request, noBotSettings());
      expect(field('notifications-bot-remove')).toBeNull();
    });
  });

  describe('the fields that save themselves', () => {
    it('saves the switch at once with the stored values of the other fields and no token', async () => {
      await create(ownerNotificationSettingsOf({ telegramEnabled: false }));

      const input = field<HTMLInputElement>('notifications-enabled');
      input.checked = true;
      input.dispatchEvent(new Event('change', { bubbles: true }));
      const request = put();

      expect(request.request.body).toEqual({ telegramEnabled: true, language: pageLanguage(), linkBaseUrl: 'http://127.0.0.1:5080', botToken: null });
      await answerSave(request, ownerNotificationSettingsOf({ telegramEnabled: true }));
    });

    it('puts the switch back when the save is refused', async () => {
      await create(ownerNotificationSettingsOf({ telegramEnabled: false }));

      const input = field<HTMLInputElement>('notifications-enabled');
      input.checked = true;
      input.dispatchEvent(new Event('change', { bubbles: true }));
      put().flush(null, { status: 500, statusText: 'x' });
      await settle(fixture);

      expect(input.checked).toBe(false);
      expect(textOf(field('notifications-error'))).not.toBe('');
    });

    it('sends the language of the page instead of a different stored language', async () => {
      await create(ownerNotificationSettingsOf({ telegramEnabled: false, language: 'it' }));
      expect(pageLanguage()).not.toBe('it');

      const input = field<HTMLInputElement>('notifications-enabled');
      input.checked = true;
      input.dispatchEvent(new Event('change', { bubbles: true }));
      const request = put();

      expect(request.request.body.language).toBe(pageLanguage());
      await answerSave(request, ownerNotificationSettingsOf({ telegramEnabled: true, language: pageLanguage() }));
    });

    it('saves the address when the field is left, but only after it was edited', async () => {
      await create();
      const link = field<HTMLInputElement>('notifications-link');

      link.dispatchEvent(new Event('blur'));
      await settle(fixture);
      http.expectNone(`${BASE}/settings`);

      link.value = ' https://distill.example ';
      link.dispatchEvent(new Event('input', { bubbles: true }));
      link.dispatchEvent(new Event('blur'));
      const request = put();

      expect(request.request.body).toEqual({ telegramEnabled: true, language: pageLanguage(), linkBaseUrl: 'https://distill.example', botToken: null });
      await answerSave(request, ownerNotificationSettingsOf({ linkBaseUrl: 'https://distill.example' }));
    });

    it('shows the fixed public address read-only in the internet mode and never saves it', async () => {
      await create(ownerNotificationSettingsOf({ linkBaseUrl: 'https://distill.example', linkBaseUrlFixed: true }));
      const link = field<HTMLInputElement>('notifications-link');

      expect(link.value).toBe('https://distill.example');
      expect(link.readOnly).toBe(true);
      expect(field<HTMLElement>('notifications-link-hint').textContent?.trim()).toBe(
        'In the internet mode the link always points to the public address of Distill; it is set on the server and cannot be changed here.',
      );
      link.value = 'https://evil.example';
      link.dispatchEvent(new Event('input', { bubbles: true }));
      link.dispatchEvent(new Event('blur'));
      await settle(fixture);
      http.expectNone(`${BASE}/settings`);
    });

    it('sends an emptied address as no address and shows the refusal of a wrong one', async () => {
      await create();
      const link = field<HTMLInputElement>('notifications-link');

      link.value = 'ftp://x';
      link.dispatchEvent(new Event('input', { bubbles: true }));
      link.dispatchEvent(new Event('blur'));
      put().flush({ errors: { LinkBaseUrl: ['x'] } }, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(textOf(field('notifications-error'))).toContain('This address is not allowed.');
      expect(link.value).toBe('ftp://x');

      link.value = '';
      link.dispatchEvent(new Event('input', { bubbles: true }));
      link.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      expect(put().request.body.linkBaseUrl).toBeNull();
    });
  });

  describe('the line about the channel', () => {
    it.each([
      [noBotSettings(), 'No bot set up yet.'],
      [ownerNotificationSettingsOf({ paired: false, channelState: 'NotConfigured' }), 'Bot stored, but not yet connected to your chat.'],
      [ownerNotificationSettingsOf({ telegramEnabled: false }), 'Ready, but switched off: nothing is sent.'],
      [
        ownerNotificationSettingsOf({ channelState: 'TokenRejected' }),
        'Telegram refused the bot token. Nothing is sent until you save a new token.',
      ],
      [
        ownerNotificationSettingsOf({ channelState: 'RecipientUnreachable' }),
        'Telegram cannot reach your chat (bot blocked or chat never started). Nothing is sent until you connect again.',
      ],
    ])('says it for %#', async (settings, text) => {
      await create(settings);

      expect(textOf(field('notifications-status'))).toBe(text);
    });

    it('adds when the last message was sent', async () => {
      await create(ownerNotificationSettingsOf({ lastSentUtc: '2026-12-03T08:00:00Z' }));

      expect(textOf(field('notifications-status'))).toMatch(/^Ready\. Last message: .+\.$/);
    });
  });

  describe('the assistant help', () => {
    it('is offered as an icon command only while no bot is set up', async () => {
      await create(noBotSettings());

      const help = field<HTMLButtonElement>('notifications-assistant-help');
      expect(help.getAttribute('title')).toBe('Ask Distill how to set up the Telegram bot');
      expect(textOf(help)).toBe('');
    });

    it.each([
      ownerNotificationSettingsOf(),
      ownerNotificationSettingsOf({ paired: false, channelState: 'NotConfigured' }),
      ownerNotificationSettingsOf({ channelState: 'TokenRejected' }),
    ])('is not offered once a bot is stored (%#)', async (settings) => {
      await create(settings);

      expect(field('notifications-assistant-help')).toBeNull();
    });

    it('asks the fixed question, which names no token, opens the transcript and survives a missing model', async () => {
      await create(noBotSettings());
      const turns = TestBed.inject(AssistantTurnService);

      field('notifications-assistant-help').click();
      await settle(fixture);

      const question = 'How do I set up the Telegram bot for my notifications? What are the steps?';
      expect(stream.open).toHaveBeenCalledTimes(1);
      expect(stream.open.mock.calls[0][0]).toBe(question);
      expect(question.toLowerCase()).not.toContain('token');
      expect(turns.overlayOpen()).toBe(true);
      expect(turns.messages().map((line) => line.content)).toEqual([question]);
      expect(turns.errorCode()).toBe('NoModel');
      expect(turns.running()).toBe(false);
    });

    it('is disabled while a turn runs and sends nothing then', async () => {
      await create(noBotSettings());
      TestBed.inject(AssistantTurnService).running.set(true);
      await settle(fixture);

      const help = field<HTMLButtonElement>('notifications-assistant-help');
      expect(help.disabled).toBe(true);
      help.click();

      expect(stream.open).not.toHaveBeenCalled();
    });
  });

  describe('the pairing', () => {
    it('is not offered without a bot', async () => {
      await create(noBotSettings());

      expect(field('notifications-pairing')).toBeNull();
    });

    it('offers connect without a chat and the link, minutes and cancel while it waits', async () => {
      await create(ownerNotificationSettingsOf({ paired: false, chatIdEnding: null, pairedUtc: null, channelState: 'NotConfigured' }));
      expect(field('notifications-pairing-disconnect')).toBeNull();

      field('notifications-pairing-connect').click();
      call('POST', 'pairing').flush(START);
      await settle(fixture);

      const link = field<HTMLAnchorElement>('notifications-pairing-link');
      expect(link.getAttribute('href')).toBe(START.deepLink);
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(link.hasAttribute('title')).toBe(false);
      expect(textOf(link)).toBe('Open in Telegram');
      expect(textOf(field('notifications-pairing-minutes'))).toBe('Distill is waiting for your message. The code works for about 10 more min.');
      expect(host.textContent).not.toContain('AbC123');
      expect(wait.requested).toEqual([3000]);
    });

    it('shows the time and the last digits, the hint and the icons to confirm or cancel, and no link, when a message arrived', async () => {
      await create(ownerNotificationSettingsOf({ paired: false, chatIdEnding: null, pairedUtc: null, channelState: 'NotConfigured' }));
      field('notifications-pairing-connect').click();
      call('POST', 'pairing').flush(START);
      await settle(fixture);

      wait.elapse();
      call('POST', 'pairing/check').flush({ state: 'Received', receivedUtc: '2026-12-03T12:03:00Z', chatIdEnding: '4711' });
      await settle(fixture);

      expect(textOf(field('notifications-pairing-received'))).toMatch(/^Message received at .+ from the chat …4711\. Is that your chat\?$/);
      expect(textOf(field('notifications-pairing-received-hint'))).toBe(
        'If you did not tap Start in Telegram at that moment, cancel and connect again.',
      );
      expect(field('notifications-pairing-link')).toBeNull();
      expect(field('notifications-pairing-confirm').getAttribute('title')).toBe('Yes, this is my chat');
      expect(field('notifications-pairing-cancel').getAttribute('title')).toBe('Cancel');
      expect(host.innerHTML).not.toContain('AbC123');
    });

    it('confirms without sending a chat, thanks with a toast and reloads', async () => {
      await create(ownerNotificationSettingsOf({ paired: false, chatIdEnding: null, pairedUtc: null, channelState: 'NotConfigured' }));
      field('notifications-pairing-connect').click();
      call('POST', 'pairing').flush(START);
      await settle(fixture);
      wait.elapse();
      call('POST', 'pairing/check').flush({ state: 'Received', receivedUtc: '2026-12-03T12:03:00Z', chatIdEnding: '4711' });
      await settle(fixture);

      field('notifications-pairing-confirm').click();
      const request = call('POST', 'pairing/confirm');
      expect(request.request.body).toBeNull();
      request.flush(null, NO_CONTENT);
      await settle(fixture);
      http.expectOne(`${BASE}/settings`).flush(ownerNotificationSettingsOf());
      await settle(fixture);

      expect(textOf(field('notifications-pairing-connected'))).toMatch(/^Connected to the chat …4711 since .+\.$/);
    });

    it('cancels while it waits and stops polling', async () => {
      await create(ownerNotificationSettingsOf({ paired: false, chatIdEnding: null, pairedUtc: null, channelState: 'NotConfigured' }));
      field('notifications-pairing-connect').click();
      call('POST', 'pairing').flush(START);
      await settle(fixture);

      field('notifications-pairing-cancel').click();
      call('DELETE', 'pairing').flush(null, NO_CONTENT);
      await settle(fixture);

      expect(wait.pendingCount).toBe(0);
      expect(field('notifications-pairing-link')).toBeNull();
      expect(field('notifications-pairing-connect')).not.toBeNull();
    });

    it('stops polling when the page is left', async () => {
      await create(ownerNotificationSettingsOf({ paired: false, chatIdEnding: null, pairedUtc: null, channelState: 'NotConfigured' }));
      field('notifications-pairing-connect').click();
      call('POST', 'pairing').flush(START);
      await settle(fixture);

      fixture.destroy();

      expect(wait.pendingCount).toBe(0);
    });

    it('says that the code is no longer valid, with the icon to connect again', async () => {
      await create(ownerNotificationSettingsOf({ paired: false, chatIdEnding: null, pairedUtc: null, channelState: 'NotConfigured' }));
      field('notifications-pairing-connect').click();
      call('POST', 'pairing').flush(START);
      await settle(fixture);

      wait.elapse();
      call('POST', 'pairing/check').flush({ state: 'Expired', receivedUtc: null, chatIdEnding: null });
      await settle(fixture);

      expect(textOf(field('notifications-pairing-expired'))).toBe('The code has expired. Connect again.');
      expect(field('notifications-pairing-connect')).not.toBeNull();
    });

    it('shows the paired chat and disconnects with a DELETE', async () => {
      await create();
      expect(textOf(field('notifications-pairing-connected'))).toMatch(/^Connected to the chat …4711 since /);

      field('notifications-pairing-disconnect').click();
      call('DELETE', 'recipient').flush(null, NO_CONTENT);
      await settle(fixture);
      http.expectOne(`${BASE}/settings`).flush(ownerNotificationSettingsOf({ paired: false, chatIdEnding: null, pairedUtc: null, channelState: 'NotConfigured' }));
      await settle(fixture);

      expect(field('notifications-pairing-none')).not.toBeNull();
    });

    it('needs a stored token first when the API answers 409 NoBot', async () => {
      await create(ownerNotificationSettingsOf({ paired: false, chatIdEnding: null, pairedUtc: null, channelState: 'NotConfigured' }));

      field('notifications-pairing-connect').click();
      call('POST', 'pairing').flush({ code: 'NoBot' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(textOf(field('notifications-pairing-error'))).toBe('Save the bot token first.');
    });
  });

  describe('the test message', () => {
    it('is disabled without a ready, paired channel', async () => {
      await create(ownerNotificationSettingsOf({ paired: false, channelState: 'NotConfigured' }));

      expect(field<HTMLButtonElement>('notifications-test').disabled).toBe(true);
    });

    it('is disabled when Telegram refused the token', async () => {
      await create(ownerNotificationSettingsOf({ channelState: 'TokenRejected' }));

      expect(field<HTMLButtonElement>('notifications-test').disabled).toBe(true);
    });

    it.each([
      ['Delivered', 'Test message sent.'],
      ['Ambiguous', 'The test message was sent, but it is unclear whether it arrived. Check Telegram.'],
      ['NotSent', 'Not sent: Telegram could not be reached. Try again later.'],
      ['TokenRejected', 'Telegram refused the bot token.'],
      ['RecipientUnreachable', 'Telegram cannot reach your chat.'],
      ['Refused', 'The test message was not accepted.'],
    ])('shows the outcome %s and reloads the state', async (outcome, text) => {
      await create();

      field('notifications-test').click();
      call('POST', 'test').flush({ outcome });
      await settle(fixture);
      http.expectOne(`${BASE}/settings`).flush(ownerNotificationSettingsOf());
      await settle(fixture);

      expect(textOf(field('notifications-test-result'))).toBe(text);
    });

    it('names the seconds of the cooldown', async () => {
      await create();

      field('notifications-test').click();
      call('POST', 'test').flush({ code: 'Cooldown' }, { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '42' } });
      await settle(fixture);

      expect(textOf(field('notifications-test-result'))).toBe('Please wait a moment: the next test message is possible in 42 s.');
    });

    it('says when the channel is not ready according to the API', async () => {
      await create();

      field('notifications-test').click();
      call('POST', 'test').flush({ code: 'NotReady' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(textOf(field('notifications-test-result'))).toBe('The test message works only when the bot is ready.');
    });
  });
});
