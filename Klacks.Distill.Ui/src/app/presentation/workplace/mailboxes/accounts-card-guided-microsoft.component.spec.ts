// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ApplicationRef, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { of, Subject } from 'rxjs';
import { AssistantBarCollapseService } from '../../../application/assistant/assistant-bar-collapse.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { FirstStepGuideService } from '../../../application/assistant/first-step-guide.service';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { CLOCK } from '../../../application/polling/clock.token';
import { WAIT } from '../../../application/polling/wait.token';
import { setupPlaybookRefreshInterceptor } from '../../../application/setup-playbook/setup-playbook-refresh.interceptor';
import { SetupPlaybookRunService } from '../../../application/setup-playbook/setup-playbook-run.service';
import { ChannelSetupOverview } from '../../../domain/models/channel-setup/channel-setup-overview.interface';
import { MailboxProposal } from '../../../domain/models/mailboxes/mailbox-proposal.interface';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { MicrosoftSignInStart } from '../../../domain/models/microsoft/microsoft-sign-in-start.interface';
import { DataChannelSetupService } from '../../../infrastructure/api/data-channel-setup.service';
import { DataSetupPlaybookService } from '../../../infrastructure/api/data-setup-playbook.service';
import { channelSetupEntryOf, channelSetupOverviewOf } from '../../../testing/channel-setup.testing';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { nextFrame, noAnimationProvider } from '../../../testing/real-modal.testing';
import { setupPlaybookRunOf } from '../../../testing/setup-playbook.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AccountsCardComponent } from './accounts-card.component';
import { TelegramSignInDialogComponent } from './telegram-sign-in-dialog/telegram-sign-in-dialog.component';

const LIST = '/api/source-accounts';
const PROPOSAL = '/api/mailbox-settings/proposal';
const START = '/api/microsoft-sign-ins';
const COMPLETE = '/api/microsoft-sign-ins/sign-in-1/complete';
const OPEN_LINKS_START = '/api/microsoft-sign-ins/accounts/m-1/open-links';
const CREATED = { status: 201, statusText: 'Created' };
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const OFFER = 'So that you can open mails in Outlook straight from Distill';

const MICROSOFT_ACCOUNT: SourceAccountSummary = {
  id: 'm-1',
  displayName: 'anna@hotmail.com',
  host: 'outlook.office365.com',
  userName: 'anna@hotmail.com',
  folder: 'INBOX',
  isEnabled: true,
  lastSyncUtc: null,
  lastError: null,
  authKind: 'MicrosoftOAuth',
  needsSignIn: false,
  kind: 'Imap',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
};

const MICROSOFT_PROPOSAL: MailboxProposal = {
  address: 'anna@hotmail.com',
  domain: 'hotmail.com',
  kind: 'Microsoft',
  source: 'KnownProvider',
  providerName: 'Outlook.com',
  host: null,
  port: null,
  useSsl: null,
  userName: 'anna@hotmail.com',
  appPasswordLikely: false,
  microsoftSignInConfigured: true,
};

const STARTED: MicrosoftSignInStart = {
  signInId: 'sign-in-1',
  userCode: 'ABCD-EFGH',
  verificationUri: 'https://microsoft.com/devicelogin',
  expiresUtc: '2026-12-10T10:15:00Z',
  intervalSeconds: 5,
};

const guiding = (mailDone: boolean): ChannelSetupOverview =>
  channelSetupOverviewOf({
    state: 'Guiding',
    channels: [
      channelSetupEntryOf({ chosen: true, done: mailDone, accounts: mailDone ? 1 : 0 }),
      channelSetupEntryOf({
        kind: 'Telegram',
        nameKey: 'account-kind.telegram',
        needKey: 'channel-setup.need.telegram',
        helpKey: 'channel-setup.help.telegram',
        chosen: true,
      }),
    ],
    open: mailDone ? ['Telegram'] : ['Imap', 'Telegram'],
  });

describe('AccountsCardComponent: a Microsoft mailbox added through the channel setup guide', () => {
  let fixture: ComponentFixture<AccountsCardComponent>;
  let http: HttpTestingController;
  let wait: ManualWait;
  let guide: ChannelSetupGuideService;
  let modal: NgbModal;
  let opened: ReturnType<typeof vi.spyOn>;
  let serverOverview: ChannelSetupOverview;

  const render = async (): Promise<void> => {
    TestBed.inject(ApplicationRef).tick();
    await settle(fixture);
    TestBed.inject(ApplicationRef).tick();
    await nextFrame();
    await settle(fixture);
  };
  const topModal = (): HTMLElement | null => {
    const windows = document.body.querySelectorAll<HTMLElement>('ngb-modal-window');
    return windows.length === 0 ? null : windows[windows.length - 1];
  };
  const inTop = <T extends HTMLElement>(selector: string): T | null => topModal()?.querySelector<T>(selector) ?? null;
  const clickInTop = async (selector: string): Promise<void> => {
    inTop<HTMLButtonElement>(selector)!.click();
    await render();
  };
  const answerList = (accounts: readonly SourceAccountSummary[]): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush(accounts));
  };
  const openedTelegram = (): boolean => opened.mock.calls.some((call: unknown[]) => call[0] === TelegramSignInDialogComponent);

  const configure = (): void => {
    wait = new ManualWait();
    serverOverview = guiding(false);
    TestBed.configureTestingModule({
      imports: [AccountsCardComponent],
      providers: [
        provideHttpClient(withInterceptors([setupPlaybookRefreshInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        noAnimationProvider,
        { provide: WAIT, useValue: wait.wait },
        { provide: CLOCK, useValue: () => Date.parse('2026-12-10T10:00:00Z') },
        {
          provide: DataChannelSetupService,
          useValue: {
            overview: () => of(serverOverview),
            claimAutoOpen: () => of({ claimed: false, overview: null }),
            choose: () => of(undefined),
            skip: () => of(undefined),
            postpone: () => of(undefined),
            finish: () => of(undefined),
          },
        },
        {
          provide: DataSetupPlaybookService,
          useValue: {
            run: () => of(setupPlaybookRunOf({ playbookKey: 'mail-microsoft' })),
            start: () => of(setupPlaybookRunOf()),
            end: () => of(undefined),
            pick: () => of(undefined),
          },
        },
        { provide: FirstStepGuideService, useValue: { lead: vi.fn() } },
        { provide: AssistantBarCollapseService, useValue: { expand: vi.fn() } },
        {
          provide: AssistantTurnService,
          useValue: {
            navigations: new Subject<SourceKind>(),
            guideOpenings: new Subject<void>(),
            answerEvents: new Subject<unknown>(),
            closeOverlay: vi.fn(),
            running: signal(false),
            askSetupHelp: () => Promise.resolve(false),
          },
        },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    modal = TestBed.inject(NgbModal);
    opened = vi.spyOn(modal, 'open');
    guide = TestBed.inject(ChannelSetupGuideService);
    TestBed.inject(SetupPlaybookRunService);
  };

  const signInThroughTheGuide = async (beforeTheAnswer: () => Promise<void> = async () => undefined): Promise<void> => {
    configure();
    fixture = TestBed.createComponent(AccountsCardComponent);
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: LIST }).flush([]);
    await render();

    guide.continueGuide();
    await render();
    expect(guide.view()).toBe('channel');
    expect(guide.current()).toBe('Imap');

    typeInto(inTop<HTMLInputElement>('#mailbox-add-address')!, MICROSOFT_PROPOSAL.address);
    await render();
    await clickInTop('#mailbox-add-next');
    http.expectOne({ method: 'POST', url: PROPOSAL }).flush(MICROSOFT_PROPOSAL);
    await render();
    answerList([]);
    await render();
    http.expectOne({ method: 'POST', url: START }).flush(STARTED);
    await render();
    expect(textOf(inTop('#device-code-value'))).toBe('ABCD-EFGH');

    wait.elapse();
    await render();
    const complete: TestRequest = http.expectOne({ method: 'POST', url: COMPLETE });
    await beforeTheAnswer();
    serverOverview = guiding(true);
    complete.flush({ accountId: 'm-1', renewed: false, mailboxVerified: true }, CREATED);
    await render();
  };

  afterEach(() => {
    try {
      modal.dismissAll();
      answerList([]);
      http.match(() => true).filter((request) => !request.cancelled).forEach((request) => request.flush(null, NO_CONTENT));
      answerLinkedDeviceReads(http);
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('offers "Open in Outlook" after the sign-in, and the guide moves on only after the offer is answered', async () => {
    await signInThroughTheGuide();

    expect(textOf(inTop('#device-code-open-links-offer'))).toContain(OFFER);
    expect(openedTelegram()).toBe(false);
    expect(guide.current()).toBe('Imap');

    await clickInTop('#device-code-later');
    answerList([MICROSOFT_ACCOUNT]);
    await render();

    expect(guide.current()).toBe('Telegram');
    expect(openedTelegram()).toBe(true);
  });

  it('keeps the guide waiting while "Open in Outlook" is set up, and moves on once that sign-in is closed', async () => {
    await signInThroughTheGuide();

    await clickInTop('#device-code-set-up-now');
    answerList([MICROSOFT_ACCOUNT]);
    await render();
    http.expectOne({ method: 'POST', url: OPEN_LINKS_START }).flush(STARTED);
    await render();

    expect(textOf(inTop('.modal-title'))).toBe('Set up opening in Outlook: anna@hotmail.com');
    expect(openedTelegram()).toBe(false);

    await clickInTop('#device-code-close');
    answerList([MICROSOFT_ACCOUNT]);
    await render();

    expect(openedTelegram()).toBe(true);
  });

  it('still offers "Open in Outlook" when the dialog was closed while Microsoft confirmed, and the guide waits for the answer', async () => {
    await signInThroughTheGuide(async () => {
      await clickInTop('#device-code-close');
      expect(textOf(inTop('#device-code-status'))).toBe('Ending the sign-in …');
    });

    expect(textOf(inTop('#device-code-open-links-offer'))).toContain(OFFER);
    expect(openedTelegram()).toBe(false);

    await clickInTop('#device-code-later');
    answerList([MICROSOFT_ACCOUNT]);
    await render();

    expect(openedTelegram()).toBe(true);
  });
});
