// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal, Type, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { settle } from '../../../testing/dom.testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AccountsCardComponent } from './accounts-card.component';
import { HackerNewsAddDialogComponent } from './hacker-news-add-dialog/hacker-news-add-dialog.component';
import { MailboxAddDialogComponent } from './mailbox-add-dialog/mailbox-add-dialog.component';
import { TelegramSignInDialogComponent } from './telegram-sign-in-dialog/telegram-sign-in-dialog.component';

const LIST = '/api/source-accounts';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

const account = (id: string): SourceAccountSummary => ({
  id,
  displayName: `Konto ${id}`,
  host: '',
  userName: 'Anna',
  folder: '',
  isEnabled: true,
  lastSyncUtc: null,
  lastError: null,
  authKind: 'TelegramSession',
  needsSignIn: false,
  kind: 'Telegram',
  processingMode: 'NotifyOnly',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  iconKey: null,
});

describe('AccountsCardComponent: the channel setup guide', () => {
  let fixture: ComponentFixture<AccountsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let pendingAdd: WritableSignal<SourceKind | null>;
  let takePendingAdd: ReturnType<typeof vi.fn>;
  let accountsChanged: ReturnType<typeof vi.fn>;
  let openSelection: ReturnType<typeof vi.fn>;
  let modalOpen: ReturnType<typeof vi.spyOn>;

  const configure = (): void => {
    TestBed.configureTestingModule({
      imports: [AccountsCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        noAnimationProvider,
        { provide: ChannelSetupGuideService, useValue: { pendingAdd, takePendingAdd, accountsChanged, openSelection } },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    modalOpen = vi.spyOn(TestBed.inject(NgbModal), 'open');
  };

  const create = async (accounts: readonly SourceAccountSummary[]): Promise<void> => {
    fixture = TestBed.createComponent(AccountsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: LIST }).flush(accounts);
    await renderAll(fixture);
  };

  const answerList = (accounts: readonly SourceAccountSummary[]): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush(accounts));
  };

  const openedDialogs = (): unknown[] => modalOpen.mock.calls.map((call: unknown[]) => call[0]);

  beforeEach(() => {
    pendingAdd = signal<SourceKind | null>(null);
    takePendingAdd = vi.fn(() => {
      const kind = pendingAdd();
      pendingAdd.set(null);
      return kind;
    });
    accountsChanged = vi.fn();
    openSelection = vi.fn();
  });

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      answerList([]);
      http.match(() => true).filter((request) => !request.cancelled).forEach((request) => request.flush(null, NO_CONTENT));
      answerLinkedDeviceReads(http);
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  describe('a pending kind of the guide opens the add dialog of exactly that kind', () => {
    const cases: [SourceKind, Type<unknown>][] = [
      ['Telegram', TelegramSignInDialogComponent],
      ['Imap', MailboxAddDialogComponent],
      ['HackerNews', HackerNewsAddDialogComponent],
    ];

    it.each(cases)('%s, asked before the card exists (the guide opens the settings first)', async (kind, dialog) => {
      configure();
      pendingAdd.set(kind);

      await create([]);

      expect(openedDialogs()).toEqual([dialog]);
      expect(takePendingAdd).toHaveBeenCalledTimes(1);
      expect(pendingAdd()).toBeNull();
    });

    it.each(cases)('%s, asked while the card is shown', async (kind, dialog) => {
      configure();
      await create([]);
      expect(openedDialogs()).toEqual([]);

      pendingAdd.set(kind);
      await renderAll(fixture);

      expect(openedDialogs()).toEqual([dialog]);
      expect(takePendingAdd).toHaveBeenCalledTimes(1);
    });
  });

  it('a changed account list tells the guide, the first load does not', async () => {
    configure();
    await create([account('a-1')]);
    expect(accountsChanged).not.toHaveBeenCalled();

    fixture.componentInstance['page'].load();
    answerList([account('a-1'), account('a-2')]);
    await settle(fixture);

    expect(accountsChanged).toHaveBeenCalledTimes(1);
  });

  it('the button "Kanal mit Hilfe hinzufügen" starts the selection', async () => {
    configure();
    await create([]);

    const button = host.querySelector('button.add-with-help') as HTMLButtonElement;
    expect(button.getAttribute('aria-label')).toBe('Add a channel with help');
    button.click();

    expect(openSelection).toHaveBeenCalledTimes(1);
    expect(openedDialogs()).toEqual([]);
  });
});
