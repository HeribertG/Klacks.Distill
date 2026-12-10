// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { NgTemplateOutlet } from '@angular/common';
import { Component, importProvidersFrom, inject } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { CLOCK } from '../../../application/polling/clock.token';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { NoteStateCounts } from '../../../domain/models/notes/note-state-counts.interface';
import { PagedList } from '../../../domain/models/shared/paged-list.interface';
import { PreferenceStorageService } from '../../../infrastructure/storage/preference-storage.service';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { noteOf } from '../../../testing/note.testing';
import { inModal, modalAccessibleName, modalIsOpen, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { HeaderSlotService } from '../../surface/header/header-slot.service';
import { ToastService } from '../../toast/toast.service';
import { NotesComponent } from './notes.component';

@Component({
  selector: 'app-page-with-header',
  imports: [NgTemplateOutlet, NotesComponent],
  template: `<div class="test-header"><ng-container *ngTemplateOutlet="slot.template()" /></div><app-notes />`,
})
class PageWithHeaderComponent {
  readonly slot = inject(HeaderSlotService);
}

const TODAY_LOCAL_MS = new Date(2026, 11, 10, 10, 0).getTime();
const LISTED = '2026-12-10T09:00:00.000Z';
const DIGEST = 'd41d8cd98f00b204e9800998ecf8427e';
const COUNTS: NoteStateCounts = { open: 2, steppedBack: 0, done: 0, listedAtUtc: LISTED, openDigest: DIGEST, steppedBackDigest: DIGEST };
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const CREATED = { status: 201, statusText: 'Created' };
const RULES_URL = '/api/sender-block-rules';
const RULE = {
  id: 'r-1',
  channel: 'Mail',
  scope: 'Address',
  sender: 'jobs-noreply@linkedin.com',
  subjectPhrase: null,
  hitCount: 0,
  lastHitUtc: null,
  createdUtc: '2026-12-10T08:00:00Z',
};

const ACCOUNT: SourceAccountSummary = {
  id: 'a-1',
  displayName: 'Privat',
  host: 'imap.example.org',
  userName: 'me@example.org',
  folder: 'INBOX',
  isEnabled: true,
  lastSyncUtc: null,
  lastError: null,
  authKind: 'Password',
  needsSignIn: false,
  kind: 'Imap',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
};

const mailNote = (topic: string, change: Partial<NoteListItem> = {}): NoteListItem =>
  noteOf({ messageRefId: `ref-${topic}`, topic, fromMailbox: true, senderAddress: 'jobs-noreply@linkedin.com', ...change });

const pageOf = (items: readonly NoteListItem[]): PagedList<NoteListItem> => ({ items, totalCount: items.length, page: 1, pageSize: 50 });

describe('NotesComponent: hide such mails', () => {
  let fixture: ComponentFixture<PageWithHeaderComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let toasts: ToastService;

  const settle = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  const only = (url: string): TestRequest => {
    const requests = http.match((candidate) => candidate.url === url);
    expect(requests.length).toBe(1);
    return requests[0];
  };

  const answer = async (list: PagedList<NoteListItem>): Promise<void> => {
    only('/api/notes').flush(list);
    only('/api/notes/counts').flush(COUNTS);
    await settle();
  };

  const open = async (list: PagedList<NoteListItem>): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [PageWithHeaderComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: CLOCK, useValue: () => TODAY_LOCAL_MS },
        { provide: PreferenceStorageService, useValue: { read: () => null, write: vi.fn() } },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
        noAnimationProvider,
      ],
    });
    TestBed.inject(TranslateService).use('en');
    http = TestBed.inject(HttpTestingController);
    toasts = TestBed.inject(ToastService);
    await TestBed.inject(Router).navigateByUrl('/');
    fixture = TestBed.createComponent(PageWithHeaderComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle();
    http.expectOne('/api/source-accounts').flush([ACCOUNT]);
    await answer(list);
  };

  const cards = (): HTMLElement[] => Array.from(host.querySelectorAll('article'));
  const hideCommand = (card: Element): HTMLButtonElement | null => card.querySelector<HTMLButtonElement>('button.hide-sender');
  const toastTexts = (): string[] => toasts.toasts().map((toast) => toast.textOrTpl);
  const doneWrites = (): TestRequest[] => http.match((candidate) => candidate.url === '/api/notes/ref-a/done');

  const openDialog = async (): Promise<void> => {
    (hideCommand(cards()[0]) as HTMLButtonElement).click();
    await renderAll(fixture);
  };

  const confirmInDialog = async (): Promise<TestRequest> => {
    inModal<HTMLButtonElement>('#hide-sender-confirm').click();
    await renderAll(fixture);
    return http.expectOne({ method: 'POST', url: RULES_URL });
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http
        .match((candidate) => candidate.url === '/api/notes/counts')
        .filter((request) => !request.cancelled)
        .forEach((request) => request.flush(COUNTS));
      http.verify();
    } finally {
      vi.restoreAllMocks();
      TestBed.resetTestingModule();
    }
  });

  it('offers the command as an icon with a tooltip on a mail note, before the state commands', async () => {
    await open(pageOf([mailNote('a')]));

    const command = hideCommand(cards()[0]) as HTMLButtonElement;
    expect(command.getAttribute('title')).toBe('Stop showing these in Distill');
    expect(command.getAttribute('aria-label')).toBe('Stop showing these in Distill');
    expect(command.querySelector('fa-icon')).not.toBeNull();
    expect(command.textContent?.trim()).toBe('');
    const top = cards()[0].querySelector('.note-head-main') as HTMLElement;
    expect(top.lastElementChild?.tagName.toLowerCase()).toBe('app-note-state-actions');
    expect(top.lastElementChild?.previousElementSibling?.tagName.toLowerCase()).toBe('app-note-hide-sender-command');
  });

  it('offers it for a notification mail of a service, but not for a chat note, a note without mailbox or a forged sender', async () => {
    await open(
      pageOf([
        mailNote('a', { platform: 'LinkedIn', serviceAuthenticity: 'Verified' }),
        mailNote('chat', { platform: 'Slack', fromMailbox: false, chatContext: 'DirectMessage' }),
        noteOf({ messageRefId: 'ref-unknown', topic: 'unknown' }),
        mailNote('forged', { platform: 'LinkedIn', serviceAuthenticity: 'Failed' }),
        mailNote('no-address', { senderAddress: '' }),
      ]),
    );

    expect(cards().map((card) => hideCommand(card) !== null)).toEqual([true, false, false, false, false]);
  });

  it('opens the dialog with the sender, makes the rule, says so and marks the note done on the way of "Done", with undo', async () => {
    await open(pageOf([mailNote('a'), mailNote('b')]));

    await openDialog();
    expect(modalIsOpen()).toBe(true);
    expect(modalAccessibleName()).toBe('Stop showing such mails in Distill');
    expect(inModal('#hide-sender-sender').textContent?.trim()).toBe('jobs-noreply@linkedin.com');
    expect(inModal<HTMLInputElement>('#hide-sender-mark-done').checked).toBe(true);

    const post = await confirmInDialog();
    expect(post.request.body).toEqual({ messageRefId: 'ref-a', subjectPhrase: null, wholeDomain: false });
    post.flush(RULE, CREATED);
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(false);
    const done = only('/api/notes/ref-a/done');
    expect(done.request.method).toBe('PUT');
    done.flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([mailNote('b')]));

    expect(toastTexts()).toEqual(['Hidden and marked as done.']);
    expect(toasts.toasts()[0].actionText).toBe('Undo');
  });

  it('offers no whole domain in the dialog for a domain of a recognised service, also without a service verdict', async () => {
    await open(pageOf([mailNote('a', { knownServiceDomain: true, serviceKey: null })]));

    await openDialog();

    expect(modalIsOpen()).toBe(true);
    expect(inModal('#hide-sender-whole-domain')).toBeNull();
  });

  it('offers the whole domain in the dialog for a plain mail note and hints that its unverified sender might be forged', async () => {
    await open(pageOf([mailNote('a')]));

    await openDialog();

    expect(inModal('#hide-sender-whole-domain')).not.toBeNull();
    expect(inModal('#hide-sender-unverified-hint')).not.toBeNull();
  });

  it('gives no forgery hint for a verified sender', async () => {
    await open(pageOf([mailNote('a', { platform: 'LinkedIn', serviceKey: 'linkedin', serviceAuthenticity: 'Verified', knownServiceDomain: true })]));

    await openDialog();

    expect(inModal('#hide-sender-unverified-hint')).toBeNull();
  });

  it('makes the rule but keeps the note open when "mark this note as done" was unchecked', async () => {
    await open(pageOf([mailNote('a')]));

    await openDialog();
    inModal<HTMLInputElement>('#hide-sender-mark-done').click();
    await renderAll(fixture);
    const post = await confirmInDialog();
    post.flush(RULE, CREATED);
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(false);
    expect(doneWrites().length).toBe(0);
    expect(cards().length).toBe(1);
    expect(toastTexts()).toEqual(['Hidden. New matching mails no longer appear in Distill.']);
  });

  it('sends nothing and keeps the note when the dialog is cancelled', async () => {
    await open(pageOf([mailNote('a')]));

    await openDialog();
    inModal<HTMLButtonElement>('#hide-sender-cancel').click();
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(false);
    http.expectNone(RULES_URL);
    expect(doneWrites().length).toBe(0);
    expect(toastTexts()).toEqual([]);
  });
});
