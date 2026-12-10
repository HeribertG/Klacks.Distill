// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { SourceAccountSummary } from '../../../../domain/models/mailboxes/source-account-summary.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { StepBackSwitchComponent } from './step-back-switch.component';

const STEP_BACK = '/api/source-accounts/a-1/step-back-when-read';
const LIST = '/api/source-accounts';
const GONE = 'This account no longer exists in Distill. The list has been reloaded.';

const account = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'a-1',
  displayName: 'Privat',
  host: 'imap.example.org',
  userName: 'ich@example.org',
  folder: 'INBOX',
  isEnabled: true,
  lastSyncUtc: '2026-12-07T09:00:00Z',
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

describe('StepBackSwitchComponent', () => {
  let fixture: ComponentFixture<StepBackSwitchComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const show = async (overrides: Partial<SourceAccountSummary> = {}): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [StepBackSwitchComponent],
      providers: [englishTranslation(), provideHttpClient(), provideHttpClientTesting(), provideRouter([]), MailboxesPageService],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(StepBackSwitchComponent);
    fixture.componentRef.setInput('account', account(overrides));
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const toggle = (): HTMLInputElement => host.querySelector('#step-back-a-1') as HTMLInputElement;
  const flip = async (): Promise<void> => {
    toggle().click();
    await settle(fixture);
  };

  afterEach(() => http.verify({ ignoreCancelled: true }));

  it('is a switch with its label and its collapsed explanation, and on when the list does not say otherwise', async () => {
    await show();

    expect(textOf(host.querySelector('.explanation-title'))).toBe('What this switch does');
    expect(toggle().type).toBe('checkbox');
    expect(toggle().getAttribute('role')).toBe('switch');
    expect(toggle().checked).toBe(true);
    expect(textOf(host.querySelector('label[for="step-back-a-1"]'))).toBe('Mark read notes done automatically');
    expect(textOf(host.querySelector('#step-back-a-1-hint'))).toContain('It never marks anything as read');
    expect(textOf(host.querySelector('#step-back-a-1-hint'))).toContain('at most until they are deleted after 90 days');
    expect(toggle().getAttribute('aria-describedby')).toBe('step-back-a-1-hint');
  });

  it('renders nothing for a chat kind that is not asked for the read state', async () => {
    await show({ kind: 'Mastodon', authKind: 'MastodonToken' });

    expect(host.querySelector('.step-back-switch')).toBeNull();
  });

  it('shows a switched-off account as off', async () => {
    await show({ stepBackWhenRead: false });

    expect(toggle().checked).toBe(false);
  });

  it('stores a change at once and reads the list again', async () => {
    await show();

    await flip();

    const request = http.expectOne({ method: 'PUT', url: STEP_BACK });
    expect(request.request.body).toEqual({ enabled: false });
    request.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: LIST }).flush([account({ stepBackWhenRead: false })]);
    await settle(fixture);
    expect(host.querySelector('#step-back-a-1-error')).toBeNull();
  });

  it('puts the switch back and says why under it when the account is gone', async () => {
    await show();

    await flip();
    http.expectOne({ method: 'PUT', url: STEP_BACK }).flush(null, { status: 404, statusText: 'Not Found' });
    http.expectOne({ method: 'GET', url: LIST }).flush([]);
    await settle(fixture);

    expect(toggle().checked).toBe(true);
    expect(textOf(host.querySelector('#step-back-a-1-error'))).toBe(GONE);
    expect(toggle().getAttribute('aria-describedby')).toBe('step-back-a-1-hint step-back-a-1-error');
  });

  it('shows the value of the list again when the list still has the old value after a stored change', async () => {
    await show();

    await flip();
    http.expectOne({ method: 'PUT', url: STEP_BACK }).flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: LIST }).flush([account()]);
    fixture.componentRef.setInput('account', account());
    await settle(fixture);

    expect(toggle().checked).toBe(true);
  });

  it('puts the switch back when the change is refused because another action already runs on the account', async () => {
    await show();

    toggle().click();
    toggle().click();
    await settle(fixture);

    expect(toggle().checked).toBe(false);
    http.expectOne({ method: 'PUT', url: STEP_BACK }).flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: LIST }).flush([account({ stepBackWhenRead: false })]);
    fixture.componentRef.setInput('account', account({ stepBackWhenRead: false }));
    await settle(fixture);
    expect(toggle().checked).toBe(false);
  });

  it('is locked while another action runs on the account', async () => {
    await show();
    const page = TestBed.inject(MailboxesPageService);

    page.test('a-1');
    await settle(fixture);

    expect(toggle().disabled).toBe(true);
    http.expectOne({ method: 'POST', url: '/api/source-accounts/a-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: 1 });
    http.expectOne({ method: 'GET', url: LIST }).flush([account()]);
    await settle(fixture);
    expect(toggle().disabled).toBe(false);
  });

  describe('the hint by account kind', () => {
    const hintOf = (prefix: string): string => textOf(host.querySelector(`#${prefix}a-1-hint`));

    it('explains the Telegram read state for a Telegram account', async () => {
      await show({ kind: 'Telegram', authKind: 'TelegramSession' });

      expect(hintOf('step-back-')).toContain('near the top of your chat list');
      expect(hintOf('step-back-')).not.toContain('mailbox');
    });

    it('explains that Slack tells the read state of direct messages only', async () => {
      await show({ kind: 'Slack', authKind: 'SlackUserToken' });

      expect(hintOf('step-back-')).toContain('For mentions in channels and replies in threads Slack does not tell Distill');
    });

    it('explains what counts as answered in Telegram and in Slack', async () => {
      await show({ kind: 'Telegram', authKind: 'TelegramSession' });
      fixture.componentRef.setInput('kind', 'answered');
      await settle(fixture);
      expect(hintOf('step-back-answered-')).toContain('in a group only your reply to exactly that message');

      fixture.componentRef.setInput('account', account({ kind: 'Slack', authKind: 'SlackUserToken' }));
      await settle(fixture);
      expect(hintOf('step-back-answered-')).toContain('your later reply in that thread');
    });
  });

  describe('the answered switch', () => {
    const STEP_BACK_ANSWERED = '/api/source-accounts/a-1/step-back-when-answered';
    const answeredToggle = (): HTMLInputElement => host.querySelector('#step-back-answered-a-1') as HTMLInputElement;
    const showAnswered = async (overrides: Partial<SourceAccountSummary> = {}): Promise<void> => {
      await show(overrides);
      fixture.componentRef.setInput('kind', 'answered');
      await settle(fixture);
    };

    it('has its own label, explanation and id, and is on when the list does not say otherwise', async () => {
      await showAnswered({ stepBackWhenRead: false });

      expect(answeredToggle().checked).toBe(true);
      expect(textOf(host.querySelector('label[for="step-back-answered-a-1"]'))).toBe('Mark answered notes done automatically');
      expect(textOf(host.querySelector('#step-back-answered-a-1-hint'))).toContain('Forwarding does not count');
      expect(answeredToggle().getAttribute('aria-describedby')).toBe('step-back-answered-a-1-hint');
    });

    it('follows stepBackWhenAnswered, not the read switch', async () => {
      await showAnswered({ stepBackWhenAnswered: false });

      expect(answeredToggle().checked).toBe(false);
    });

    it('stores a change on its own route and reads the list again', async () => {
      await showAnswered();

      answeredToggle().click();
      await settle(fixture);

      const request = http.expectOne({ method: 'PUT', url: STEP_BACK_ANSWERED });
      expect(request.request.body).toEqual({ enabled: false });
      http.expectNone({ method: 'PUT', url: STEP_BACK });
      request.flush(null, { status: 204, statusText: 'No Content' });
      http.expectOne({ method: 'GET', url: LIST }).flush([account({ stepBackWhenAnswered: false })]);
    });

    it('puts the switch back and says why when the account is gone', async () => {
      await showAnswered();

      answeredToggle().click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: STEP_BACK_ANSWERED }).flush(null, { status: 404, statusText: 'Not Found' });
      http.expectOne({ method: 'GET', url: LIST }).flush([]);
      await settle(fixture);

      expect(answeredToggle().checked).toBe(true);
      expect(textOf(host.querySelector('#step-back-answered-a-1-error'))).toBe(GONE);
    });
  });
});
