// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { OpenedTab } from '../../../domain/models/notes/opened-tab.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { noteOf } from '../../../testing/note.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { DeviceCodeDialogRequest } from '../device-code-dialog/device-code-dialog-request.type';
import { DeviceCodeDialogResult } from '../device-code-dialog/device-code-dialog-result.interface';
import { DeviceCodeDialogComponent } from '../device-code-dialog/device-code-dialog.component';
import { NoteOpenButtonComponent } from './note-open-button.component';
import { OPEN_TAB } from './open-tab.token';

const ROUTE = '/api/notes/ref-1/open-link';
const OUTLOOK = 'https://outlook.live.com/owa/?ItemID=AQMk&exvsurl=1&viewmodel=ReadMessageItem';
const PERSONAL_INBOX = 'https://outlook.live.com/mail/0/';
const WORK_INBOX = 'https://outlook.office.com/mail/';
const SET_UP_TITLE = 'Set up "Open in Outlook" for "Main Email"';

const microsoftNote = (change: Partial<NoteListItem> = {}): NoteListItem =>
  noteOf({ sourceAccountName: 'Main Email', openLinkKind: 'Exact', openVia: 'SetUp', ...change });

const openedTab = (): OpenedTab & { replaced: string[] } => {
  const replaced: string[] = [];
  return {
    opener: {} as unknown,
    closed: false,
    replaced,
    location: { replace: (url: string) => replaced.push(url) },
    close: () => undefined,
  };
};

describe('NoteOpenButtonComponent, a Microsoft mail whose open links are not set up', () => {
  let fixture: ComponentFixture<NoteOpenButtonComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let tab: (OpenedTab & { replaced: string[] }) | null;
  let opened: number;
  let changed: number;
  let configured: DeviceCodeDialogRequest[];
  let finish: (result: DeviceCodeDialogResult) => void;
  let dismissDialog: () => void;
  let openSpy: ReturnType<typeof vi.spyOn>;

  const create = async (note: NoteListItem, compact = false): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [NoteOpenButtonComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        {
          provide: OPEN_TAB,
          useValue: () => {
            opened += 1;
            return tab;
          },
        },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    const result = new Promise<DeviceCodeDialogResult>((resolve, reject) => {
      finish = resolve;
      dismissDialog = () => reject(new Error('dismissed'));
    });
    result.catch(() => undefined);
    openSpy = vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue({
      componentInstance: { configure: (request: DeviceCodeDialogRequest) => configured.push(request), allowDismiss: () => true },
      result,
      dismiss: vi.fn(),
    } as unknown as NgbModalRef);
    fixture = TestBed.createComponent(NoteOpenButtonComponent);
    fixture.componentRef.setInput('note', note);
    fixture.componentRef.setInput('compact', compact);
    fixture.componentInstance.openLinksChanged.subscribe(() => (changed += 1));
    await settle(fixture);
    host = fixture.nativeElement as HTMLElement;
  };

  const control = (): HTMLElement => host.querySelector('.open-original-link') as HTMLElement;
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);

  beforeEach(() => {
    tab = openedTab();
    opened = 0;
    changed = 0;
    configured = [];
  });

  afterEach(() => http.verify());

  it.each([
    ['not set up', microsoftNote()],
    ['needing a new setup', microsoftNote()],
  ])('shows the open icon with a gear whose tooltip names the account when %s', async (_state, note) => {
    await create(note);

    const button = control();
    expect(button.tagName).toBe('BUTTON');
    expect(button.classList.contains('open-set-up')).toBe(true);
    expect(button.getAttribute('title')).toBe(SET_UP_TITLE);
    expect(button.getAttribute('aria-label')).toBe('Set up "Open in Outlook" for "Main Email", then open "Topic"');
    expect(button.querySelector('app-icon-open-external')).not.toBeNull();
    expect(button.querySelector('.set-up-gear')).not.toBeNull();
    expect(textOf(button)).toBe('');
  });

  it('keeps the gear in the compact form of the dashboard', async () => {
    await create(microsoftNote(), true);

    expect(control().classList.contains('compact')).toBe(true);
    expect(control().querySelector('.set-up-gear')).not.toBeNull();
  });

  it('opens the setup prompt of the note mailbox and asks nothing of the API on the click', async () => {
    await create(microsoftNote());

    control().click();
    await settle(fixture);

    expect(openSpy).toHaveBeenCalledWith(DeviceCodeDialogComponent, expect.objectContaining({ size: 'lg', backdrop: 'static' }));
    expect(configured).toEqual([{ mode: 'open-links', accountId: 'a-1', displayName: 'Main Email', ask: true, openMailAfter: true }]);
    expect(opened).toBe(0);
  });

  it('opens the mail of this note once the setup succeeded, and tells the list', async () => {
    await create(microsoftNote());
    control().click();
    await settle(fixture);

    finish({ completion: { accountId: 'a-1', renewed: true, mailboxVerified: true, openLinksEnabled: true }, testConnection: false, followUp: 'none' });
    await settle(fixture);

    expect(opened).toBe(1);
    http.expectOne({ method: 'POST', url: ROUTE }).flush({ linkKind: 'Exact', url: OUTLOOK });
    await settle(fixture);
    expect(tab?.replaced).toEqual([OUTLOOK]);
    expect(changed).toBe(1);
    expect(control().classList.contains('open-set-up')).toBe(false);
    expect(control().getAttribute('title')).toBe('Open the original (Outlook then marks the mail as read)');
  });

  it('gives the checked address as a link when the browser blocked the tab after the setup', async () => {
    tab = null;
    await create(microsoftNote());
    control().click();
    await settle(fixture);

    finish({ completion: { accountId: 'a-1', renewed: true, mailboxVerified: true, openLinksEnabled: true }, testConnection: false, followUp: 'none' });
    await settle(fixture);
    http.expectOne({ method: 'POST', url: ROUTE }).flush({ linkKind: 'Exact', url: OUTLOOK });
    await settle(fixture);

    expect(control().tagName).toBe('A');
    expect(control().getAttribute('href')).toBe(OUTLOOK);
  });

  it('says that Distill will not ask again and tells the list when the owner declined', async () => {
    await create(microsoftNote());
    control().click();
    await settle(fixture);

    finish({ completion: null, testConnection: false, followUp: 'declined-open-links' });
    await settle(fixture);

    expect(opened).toBe(0);
    expect(changed).toBe(1);
    expect(toastTexts()).toEqual([
      'Distill will not ask again for "Main Email". The open icon of a note now opens Outlook on the web at the inbox, not the mail.',
    ]);
  });

  it('does nothing when the prompt was closed with "Later"', async () => {
    await create(microsoftNote());
    control().click();
    await settle(fixture);

    dismissDialog();
    await settle(fixture);

    expect(opened).toBe(0);
    expect(changed).toBe(0);
    expect(control().classList.contains('open-set-up')).toBe(true);
  });

  it.each([
    ['a personal account', PERSONAL_INBOX],
    ['a work account', WORK_INBOX],
  ])('opens Outlook on the web at the inbox, without a gear, once the owner declined for %s', async (_kind, inbox) => {
    await create(microsoftNote({ openLinkKind: 'Mailbox', openVia: 'Direct', openUrl: inbox }));

    const link = control() as HTMLAnchorElement;
    expect(link.tagName).toBe('A');
    expect(link.getAttribute('href')).toBe(inbox);
    expect(link.getAttribute('title')).toBe('Open Outlook on the web (the inbox, not the mail)');
    expect(link.querySelector('.set-up-gear')).toBeNull();
  });

  it('offers no gear for a chat message even if the list says so', async () => {
    await create(microsoftNote({ platform: 'Slack', chatContext: 'DirectMessage' }));

    expect(host.querySelector('.open-set-up')).toBeNull();
  });
});
