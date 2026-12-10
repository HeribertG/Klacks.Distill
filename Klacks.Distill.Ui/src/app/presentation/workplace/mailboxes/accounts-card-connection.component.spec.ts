// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbConfig, NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { SECRET_KEY, settle, textOf, typeInto } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { mailboxConnectionTarget } from './accounts-card-mailbox-dialogs.helper';
import { AccountsCardComponent } from './accounts-card.component';

const LIST = '/api/source-accounts';
const CONNECTION = '/api/source-accounts/a-1/connection';

const account = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 'a-1',
  displayName: 'Privat',
  host: 'imap.gmx.net',
  userName: 'ich@gmx.net',
  folder: 'INBOX',
  isEnabled: true,
  lastSyncUtc: '2026-11-26T09:00:00Z',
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

const MICROSOFT = account({ id: 'm-1', displayName: 'Outlook', host: 'outlook.office365.com', userName: 'me@outlook.com', authKind: 'MicrosoftOAuth' });

const withoutAnimation = (): NgbConfig => Object.assign(new NgbConfig(), { animation: false });

describe('AccountsCardComponent: connection settings and the hint of the provider', () => {
  let fixture: ComponentFixture<AccountsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (accounts: readonly SourceAccountSummary[] = [account()]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [AccountsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), { provide: NgbConfig, useFactory: withoutAnimation }],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AccountsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: LIST }).flush(accounts);
    await settle(fixture);
  };

  const render = async (): Promise<void> => {
    TestBed.inject(ApplicationRef).tick();
    await settle(fixture);
    TestBed.inject(ApplicationRef).tick();
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.mailbox-row'));
  const button = (row: HTMLElement, cssClass: string): HTMLButtonElement => row.querySelector(`button.${cssClass}`) as HTMLButtonElement;
  const inModal = <T extends HTMLElement>(selector: string): T => document.body.querySelector(selector) as T;
  const answerList = (accounts: readonly SourceAccountSummary[] = [account()]): void => {
    http.match(LIST).filter((request) => !request.cancelled).forEach((request) => request.flush(accounts));
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      answerLinkedDeviceReads(http);
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('offers "edit connection" next to "change password" for a password mailbox, and neither for a Microsoft mailbox', async () => {
    await open([account(), MICROSOFT]);

    const connection = button(rows()[0], 'connection-button');
    expect(connection).not.toBeNull();
    expect(connection.getAttribute('aria-label')).toBe('Edit the connection of "Privat"');
    expect(button(rows()[1], 'connection-button')).toBeNull();
  });

  it('opens the connection dialog prefilled with the stored settings of the row', async () => {
    await open([account({ port: 143, useSsl: false })]);

    button(rows()[0], 'connection-button').click();
    await render();

    expect(textOf(inModal('.modal-title'))).toBe('Edit the connection of "Privat"');
    expect(inModal('ngb-modal-window')?.getAttribute('aria-labelledby')).toBe('mailbox-connection-title');
    expect(inModal<HTMLInputElement>('#mailbox-connection-host').value).toBe('imap.gmx.net');
    expect(inModal<HTMLInputElement>('#mailbox-connection-port').value).toBe('143');
    expect(inModal<HTMLInputElement>('#mailbox-connection-encryption-starttls').checked).toBe(true);
    expect(inModal<HTMLInputElement>('#mailbox-connection-user').value).toBe('ich@gmx.net');
  });

  it('saves, shows a toast, closes, and the row shows the new result', async () => {
    await open();
    button(rows()[0], 'connection-button').click();
    await render();
    typeInto(inModal<HTMLInputElement>('#mailbox-connection-password'), SECRET_KEY);
    await render();

    inModal<HTMLButtonElement>('#mailbox-connection-submit').click();
    await render();
    expect(button(rows()[0], 'connection-button').disabled).toBe(true);
    http.expectOne({ method: 'PUT', url: CONNECTION }).flush({ saved: true, test: { ok: true, kind: 'Connected', messageCount: 5 } });
    answerList();
    await render();

    expect(inModal('ngb-modal-window')).toBeNull();
    expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual(['The connection of "Privat" is saved and works.']);
    expect(textOf(rows()[0])).toContain('5 mails in the inbox');
    expect(textOf(document.body)).not.toContain(SECRET_KEY);
  });

  it('opens the password dialog with the hint of the provider of the mailbox server', async () => {
    await open();

    button(rows()[0], 'password-button').click();
    await render();

    expect(textOf(inModal('#mailbox-password-provider-hint'))).toContain('IMAP');
  });

  it('fills a list entry without port or encryption with the usual 993 and encryption from the start', () => {
    expect(mailboxConnectionTarget(account())).toEqual({
      accountId: 'a-1',
      displayName: 'Privat',
      host: 'imap.gmx.net',
      port: 993,
      useSsl: true,
      userName: 'ich@gmx.net',
    });
  });
});
