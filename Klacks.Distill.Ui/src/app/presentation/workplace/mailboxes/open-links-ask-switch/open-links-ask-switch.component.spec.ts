// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { SourceAccountSummary } from '../../../../domain/models/mailboxes/source-account-summary.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { OpenLinksAskSwitchComponent } from './open-links-ask-switch.component';

const DECLINED = '/api/source-accounts/m-1/open-links-declined';
const LIST = '/api/source-accounts';
const GONE = 'This account no longer exists in Distill. The list has been reloaded.';

const account = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'm-1',
  displayName: 'Main Email',
  host: 'outlook.office365.com',
  userName: 'ich@hotmail.com',
  folder: 'INBOX',
  isEnabled: true,
  lastSyncUtc: '2026-12-10T09:00:00Z',
  lastError: null,
  authKind: 'MicrosoftOAuth',
  needsSignIn: false,
  kind: 'Imap',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  mailOpenLinkState: 'NotSetUp',
  ...overrides,
});

describe('OpenLinksAskSwitchComponent', () => {
  let fixture: ComponentFixture<OpenLinksAskSwitchComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const show = async (overrides: Partial<SourceAccountSummary> = {}): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [OpenLinksAskSwitchComponent],
      providers: [englishTranslation(), provideHttpClient(), provideHttpClientTesting(), provideRouter([]), MailboxesPageService],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OpenLinksAskSwitchComponent);
    fixture.componentRef.setInput('account', account(overrides));
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const toggle = (): HTMLInputElement => host.querySelector('#open-links-ask-m-1') as HTMLInputElement;
  const flip = async (): Promise<void> => {
    toggle().click();
    await settle(fixture);
  };

  afterEach(() => http.verify({ ignoreCancelled: true }));

  it('is a switch with its label and its collapsed explanation, on while the owner did not decline', async () => {
    await show();

    expect(toggle().type).toBe('checkbox');
    expect(toggle().getAttribute('role')).toBe('switch');
    expect(toggle().checked).toBe(true);
    expect(textOf(host.querySelector('label[for="open-links-ask-m-1"]'))).toBe('Offer to set up "Open in Outlook" on notes');
    expect(textOf(host.querySelector('#open-links-ask-m-1-hint'))).toContain('shows a small gear');
    expect(textOf(host.querySelector('#open-links-ask-m-1-hint'))).toContain('opens Outlook on the web at the inbox, not the mail');
    expect(toggle().getAttribute('aria-describedby')).toBe('open-links-ask-m-1-hint');
  });

  it('shows nothing once the open links are set up', async () => {
    await show({ mailOpenLinkState: 'Enabled' });

    expect(toggle()).toBeNull();
  });

  it('shows a declined mailbox as off', async () => {
    await show({ mailOpenLinksDeclined: true });

    expect(toggle().checked).toBe(false);
  });

  it('stores "do not ask again" when switched off, and asks again when switched on, reading the list each time', async () => {
    await show();

    await flip();
    const off = http.expectOne({ method: 'PUT', url: DECLINED });
    expect(off.request.body).toEqual({ declined: true });
    off.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: LIST }).flush([account({ mailOpenLinksDeclined: true })]);
    await settle(fixture);

    await flip();
    const on = http.expectOne({ method: 'PUT', url: DECLINED });
    expect(on.request.body).toEqual({ declined: false });
    on.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: LIST }).flush([account()]);
    await settle(fixture);
    expect(host.querySelector('#open-links-ask-m-1-error')).toBeNull();
  });

  it('puts the switch back and says why under it when the account is gone', async () => {
    await show();

    await flip();
    http.expectOne({ method: 'PUT', url: DECLINED }).flush(null, { status: 404, statusText: 'Not Found' });
    http.expectOne({ method: 'GET', url: LIST }).flush([]);
    await settle(fixture);

    expect(toggle().checked).toBe(true);
    expect(textOf(host.querySelector('#open-links-ask-m-1-error'))).toBe(GONE);
    expect(toggle().getAttribute('aria-describedby')).toBe('open-links-ask-m-1-hint open-links-ask-m-1-error');
  });

  it('is locked while another action runs on the account', async () => {
    await show();
    const page = TestBed.inject(MailboxesPageService);

    page.test('m-1');
    await settle(fixture);
    expect(toggle().disabled).toBe(true);

    http.expectOne({ method: 'POST', url: '/api/source-accounts/m-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: 1 });
    http.expectOne({ method: 'GET', url: LIST }).flush([account()]);
    await settle(fixture);
    expect(toggle().disabled).toBe(false);
  });
});
