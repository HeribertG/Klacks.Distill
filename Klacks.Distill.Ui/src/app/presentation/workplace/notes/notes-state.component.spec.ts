// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { NgTemplateOutlet } from '@angular/common';
import { Component, importProvidersFrom, inject, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { CLOCK } from '../../../application/polling/clock.token';
import { MILLISECONDS_PER_DAY } from '../../../domain/constants/time.constants';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { NoteStateCounts } from '../../../domain/models/notes/note-state-counts.interface';
import { PagedList } from '../../../domain/models/shared/paged-list.interface';
import { PreferenceStorageService } from '../../../infrastructure/storage/preference-storage.service';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { HeaderSlotService } from '../../surface/header/header-slot.service';
import { ToastService } from '../../toast/toast.service';
import { NotesComponent } from './notes.component';

@Component({
  selector: 'app-page-with-header',
  imports: [NgTemplateOutlet, NotesComponent],
  template: `<div class="test-header"><ng-container *ngTemplateOutlet="slot.template()" /></div>@if (open()) {<app-notes />}`,
})
class PageWithHeaderComponent {
  readonly slot = inject(HeaderSlotService);
  readonly open = signal(true);
}

const TODAY_LOCAL_MS = new Date(2026, 10, 27, 10, 0).getTime();
const LISTED = '2026-11-27T09:00:00.000Z';
const OPEN_DIGEST = '9e107d9d372bb6826bd81d3542a419d6';
const EMPTY_DIGEST = 'd41d8cd98f00b204e9800998ecf8427e';
const OTHER_OPEN_DIGEST = 'e4d909c290d0fb1ca068ffaddf22cbd0';
const counts = (open: number, steppedBack: number, done: number): NoteStateCounts => ({ open, steppedBack, done, listedAtUtc: LISTED, openDigest: OPEN_DIGEST, steppedBackDigest: EMPTY_DIGEST });
const COUNTS = counts(2, 3, 4);
const MARKED = '2026-11-27T08:00:00Z';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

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

const note = (topic: string, overrides: Partial<NoteListItem> = {}): NoteListItem => ({
  messageRefId: `ref-${topic}`,
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Anna Muster',
  senderAddress: 'anna@example.org',
  subject: 'Offerte',
  receivedUtc: '2026-11-26T08:30:00Z',
  topic,
  gist: 'Anna wartet.',
  expectedAction: null,
  deadline: null,
  importance: 4,
  kind: 'Request',
  reason: 'Weil',
  gistKind: 'Summary',
  chatContext: null,
  withoutAi: false,
  openUrl: null,
  state: 'Open',
  stateReason: null,
  doneUtc: null,
  keptOpenUtc: null,
  sourceReadState: 'Unknown',
  sourceReadUtc: null,
  notice: 'None',
  ...overrides,
});

const pageOf = (items: readonly NoteListItem[]): PagedList<NoteListItem> => ({ items, totalCount: items.length, page: 1, pageSize: 50 });

describe('NotesComponent: note state', () => {
  let fixture: ComponentFixture<PageWithHeaderComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let router: Router;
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

  const answer = async (list: PagedList<NoteListItem>, shown: NoteStateCounts = COUNTS): Promise<void> => {
    only('/api/notes').flush(list);
    only('/api/notes/counts').flush(shown);
    await settle();
  };

  const open = async (list: PagedList<NoteListItem>, shown: NoteStateCounts = COUNTS, url = '/'): Promise<void> => {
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
    router = TestBed.inject(Router);
    toasts = TestBed.inject(ToastService);
    await router.navigateByUrl(url);
    fixture = TestBed.createComponent(PageWithHeaderComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle();
    http.expectOne('/api/source-accounts').flush([ACCOUNT]);
    await answer(list, shown);
  };

  const cards = (): HTMLElement[] => Array.from(host.querySelectorAll('article'));
  const text = (element: Element | null): string => (element?.textContent ?? '').replace(/\s+/g, ' ').trim();
  const action = (card: Element, name: string): HTMLButtonElement => card.querySelector(`button[data-action="${name}"]`) as HTMLButtonElement;
  const topics = (): string[] => cards().map((card) => text(card.querySelector('h2')));
  const toastTexts = (): string[] => toasts.toasts().map((toast) => toast.textOrTpl);

  const markFirstDone = async (): Promise<void> => {
    await open(pageOf([note('a'), note('b')]));
    action(cards()[0], 'done').click();
    await settle();
    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([note('b')]), counts(1, 0, 2));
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
      document.documentElement.removeAttribute('lang');
      TestBed.resetTestingModule();
    }
  });

  it('shows the tabs with their counts and presses the open tab; each card can take focus and is named by its topic', async () => {
    await open(pageOf([note('a'), note('b')]));

    expect(Array.from(host.querySelectorAll('.state-tab')).map((tab) => tab.getAttribute('aria-label'))).toEqual(['Open, 2', 'Done, 4', 'All']);
    expect(Array.from(host.querySelectorAll('.state-tab')).map((tab) => text(tab.querySelector('.tab-count') ?? document.createElement('i')))).toEqual(['(2)', '(4)', '']);
    expect(host.querySelector('.state-tab[aria-selected="true"]')?.getAttribute('aria-label')).toBe('Open, 2');
    const card = cards()[0];
    expect(card.getAttribute('tabindex')).toBe('0');
    expect(card.getAttribute('aria-labelledby')).toBe(card.querySelector('h2')?.id);
  });

  it('links the tabs and the list panel: the panel is named by the chosen tab, which in turn controls it', async () => {
    await open(pageOf([note('a')]), COUNTS, '/?state=Done');

    const panel = host.querySelector('[role="tabpanel"]') as HTMLElement;
    expect(panel.id).toBe('note-state-panel');
    expect(panel.getAttribute('aria-labelledby')).toBe('note-state-tab-Done');
    const tab = host.querySelector(`#${panel.getAttribute('aria-labelledby')}`) as HTMLElement;
    expect(tab.getAttribute('role')).toBe('tab');
    expect(tab.getAttribute('aria-selected')).toBe('true');
    expect(tab.getAttribute('aria-controls')).toBe(panel.id);
    expect(panel.querySelector('.note-list')).not.toBeNull();
    expect(panel.contains(host.querySelector('.state-tabs, [role="tablist"]'))).toBe(false);
    expect(host.querySelectorAll('[role="tabpanel"]').length).toBe(1);
  });

  describe('the sticky head', () => {
    const sticky = (): HTMLElement => host.querySelector('.notes-sticky') as HTMLElement;
    const style = (element: Element) => globalThis.getComputedStyle(element);
    const answer2 = (): void => {
      only('/api/notes').flush(manyPages(2));
    };
    const rulesOf = (selector: string): string =>
      Array.from(document.querySelectorAll('style'))
        .map((sheet) => sheet.textContent ?? '')
        .join('\n')
        .split('}')
        .filter((rule) => new RegExp(`^\\s*${selector.replace('.', '\\.')}\\[[^\\]]*\\]\\s*\\{`).test(rule))
        .join('}');
    const TRANSPARENT = /^(transparent|rgba\(0, 0, 0, 0\))$/;

    it('holds the title and the list head in one block at the start of the page, the list panel after it', async () => {
      await open(pageOf([note('a')]));

      const page = host.querySelector('.notes-page') as HTMLElement;
      expect(page.firstElementChild).toBe(sticky());
      expect(Array.from(sticky().children).map((child) => child.className.split(' ')[0])).toEqual(['notes-head', 'list-head']);
      expect(sticky().querySelector('app-note-state-tabs')).not.toBeNull();
      expect(sticky().contains(host.querySelector('[role="tabpanel"]'))).toBe(false);
      expect(sticky().contains(host.querySelector('.note-list'))).toBe(false);
    });

    const manyPages = (page = 1): PagedList<NoteListItem> => ({ items: [note('a')], totalCount: 120, page, pageSize: 50 });

    it('puts the page selection at the end of the title row, after the title, and not under the list any more', async () => {
      await open(manyPages());

      const row = host.querySelector('.notes-head') as HTMLElement;
      expect(Array.from(row.children).map((child) => child.tagName.toLowerCase())).toEqual(['h1', 'app-briefing-open-command', 'app-simple-pagination']);
      expect(sticky().contains(row.querySelector('app-simple-pagination'))).toBe(true);
      expect(row.querySelector('ngb-pagination')).not.toBeNull();
      expect(host.querySelectorAll('app-simple-pagination').length).toBe(1);
      expect((host.querySelector('[role="tabpanel"]') as HTMLElement).querySelector('app-simple-pagination')).toBeNull();
      expect(row.querySelector('.pagination')?.classList.contains('inline')).toBe(true);
      expect(rulesOf('.notes-pagination')).toMatch(/margin-inline-start:\s*auto/);
    });

    it('shows no page selection for one page, and the title row keeps its height rule', async () => {
      await open(pageOf([note('a')]));

      expect(host.querySelector('app-simple-pagination')).toBeNull();
      expect(Array.from((host.querySelector('.notes-head') as HTMLElement).children).map((child) => child.tagName.toLowerCase())).toEqual(['h1', 'app-briefing-open-command']);
      expect(rulesOf('.notes-head')).toMatch(/min-height:\s*40px/);
      expect(rulesOf('.notes-head')).toMatch(/flex-wrap:\s*wrap/);
    });

    it('keeps the page selection itself (and so its focus) while another page is read', async () => {
      await open(manyPages());
      const bar = host.querySelector('app-simple-pagination') as HTMLElement;
      const link = Array.from(bar.querySelectorAll('a.page-link')).find((anchor) => text(anchor) === '2') as HTMLAnchorElement;
      link.focus();
      link.click();
      await settle();
      answer2();
      await settle();

      expect(host.querySelector('app-simple-pagination')).toBe(bar);
      expect(host.querySelectorAll('app-simple-pagination').length).toBe(1);
      expect(bar.contains(document.activeElement)).toBe(true);
    });

    it('sticks to the top of the scrolling area with the colour of the workplace, above the cards', async () => {
      await open(pageOf([note('a')]));

      expect(style(sticky()).position).toBe('sticky');
      expect(style(sticky()).top).toBe('-16px');
      expect(style(sticky()).marginTop).toBe('-16px');
      expect(style(sticky()).paddingTop).toBe('16px');
      expect(style(sticky()).backgroundColor).toBe('var(--backgroundColorWorkplace)');
      expect(Number(style(sticky()).zIndex)).toBeGreaterThan(0);
    });

    it('measures the sticky offset from the content box of the scrolling area, so the head reaches its edges on all four sides', async () => {
      await open(pageOf([note('a')]));

      expect(style(sticky()).top).toBe(style(sticky()).marginTop);
      expect(style(sticky()).marginLeft).toBe('-24px');
      expect(style(sticky()).marginRight).toBe('-24px');
      expect(style(sticky()).paddingLeft).toBe('24px');
      expect(style(sticky()).paddingRight).toBe('24px');
      expect(style(sticky()).paddingBottom).toBe('16px');
    });

    it('draws no colour of its own behind the tab band and the tabs that are not chosen', async () => {
      await open(pageOf([note('a')]));

      const band = host.querySelector('.standard-tabs-header') as HTMLElement;
      const unchosen = Array.from(host.querySelectorAll('.nav-link:not(.active)'));
      expect(style(band).backgroundColor).toMatch(TRANSPARENT);
      expect(unchosen.length).toBe(2);
      expect(unchosen.every((tab) => TRANSPARENT.test(style(tab).backgroundColor))).toBe(true);
    });

    it('sets the chosen tab off with a fill made of the theme colours of the headline and the workplace, bold text and a bottom edge of the same fill', async () => {
      await open(pageOf([note('a')]));

      const active = Array.from(document.querySelectorAll('style'))
        .map((sheet) => sheet.textContent ?? '')
        .join(' ')
        .split('}')
        .filter((rule) => rule.includes('.nav-link') && rule.includes('.active') && rule.includes('color-mix'))
        .join('}');
      expect(active).toMatch(/background-color:\s*color-mix\(in srgb, var\(--colorHeadline\) 20%, var\(--backgroundColorWorkplace\)\)/);
      expect(active).toMatch(/border-bottom-color:\s*color-mix\(in srgb, var\(--colorHeadline\) 20%, var\(--backgroundColorWorkplace\)\)/);
      expect(active).toMatch(/color:\s*var\(--colorHeadline\)/);
      expect(active).toMatch(/font-weight:\s*600/);
      expect(host.querySelectorAll('.nav-link.active').length).toBe(1);
    });

    it('draws the line under the tabs once over the whole row, not under the tab band', async () => {
      await open(pageOf([note('a')]));

      expect(rulesOf('.list-head')).toMatch(/border-bottom:\s*1px solid/);
      expect(rulesOf('.standard-tabs-header')).toMatch(/border-bottom:\s*none/);
    });

    it('lays the mark-all command over the end of the row after the tabs, and reserves its room only while it is offered', async () => {
      await open(pageOf([note('a')]));

      const head = host.querySelector('.list-head') as HTMLElement;
      const bulk = head.querySelector('.mark-all-shown') as HTMLElement;
      expect(head.classList.contains('list-head-with-bulk')).toBe(true);
      expect(style(head).position).toBe('relative');
      expect(style(bulk).position).toBe('absolute');
      expect(head.firstElementChild?.tagName.toLowerCase()).toBe('app-note-state-tabs');
      expect(head.lastElementChild).toBe(bulk);
      expect(bulk.compareDocumentPosition(host.querySelector('[role="tab"]') as HTMLElement) & Node.DOCUMENT_POSITION_PRECEDING).toBe(Node.DOCUMENT_POSITION_PRECEDING);

      (host.querySelector('#note-state-tab-Done') as HTMLButtonElement).click();
      await settle();
      only('/api/notes').flush(pageOf([note('c', { state: 'Done' })]));
      only('/api/notes/counts').flush(COUNTS);
      await settle();

      expect(head.querySelector('.mark-all-shown')).toBeNull();
      expect(head.classList.contains('list-head-with-bulk')).toBe(false);
    });

    it('tells the page how tall the sticky head is, so a card brought into view stops below it', async () => {
      const observed: Element[] = [];
      const handlers = new Map<Element, () => void>();
      vi.stubGlobal(
        'ResizeObserver',
        class {
          constructor(private readonly handler: () => void) {}
          observe(target: Element): void {
            observed.push(target);
            handlers.set(target, this.handler);
          }
          disconnect(): void {
            observed.length = 0;
          }
        },
      );
      try {
        await open(pageOf([note('a')]));
        Object.defineProperty(sticky(), 'offsetHeight', { value: 117, configurable: true });

        handlers.get(sticky())?.();

        expect(observed).toContain(sticky());
        expect((host.querySelector('.notes-page') as HTMLElement).style.getPropertyValue('--notes-sticky-height')).toBe('117px');
      } finally {
        vi.unstubAllGlobals();
      }
    });
  });

  it('keeps the list head as it was: the tabs first, the mark-all command after them', async () => {
    await open(pageOf([note('a')]));

    const head = host.querySelector('.list-head') as HTMLElement;
    expect(head.firstElementChild?.tagName.toLowerCase()).toBe('app-note-state-tabs');
    expect(head.querySelector('.mark-all-shown')).not.toBeNull();
    expect(head.contains(host.querySelector('[role="tabpanel"]'))).toBe(false);
  });

  it('chooses the neighbour tab with the arrow key: writes it into the address and asks for that tab', async () => {
    await open(pageOf([note('a')]));
    const first = host.querySelector('#note-state-tab-Open') as HTMLButtonElement;
    first.focus();

    first.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, cancelable: true }));
    await settle();

    expect(router.url).toContain('state=Done');
    expect(document.activeElement?.id).toBe('note-state-tab-Done');
    const list = only('/api/notes');
    expect(list.request.params.get('state')).toBe('Done');
    list.flush(pageOf([]));
    only('/api/notes/counts').flush(COUNTS);
    await settle();
    expect(host.querySelector('[role="tabpanel"]')?.getAttribute('aria-labelledby')).toBe('note-state-tab-Done');
    expect(host.querySelector('#note-state-tab-Done')?.getAttribute('tabindex')).toBe('0');
  });

  it('does not take the Done key of the cards on a tab', async () => {
    await open(pageOf([note('a')]));
    const first = host.querySelector('#note-state-tab-Open') as HTMLButtonElement;
    first.focus();

    first.dispatchEvent(new KeyboardEvent('keydown', { key: 'e', bubbles: true, cancelable: true }));
    await settle();

    expect(toastTexts()).toEqual([]);
    expect(cards().length).toBe(1);
  });

  it('puts the state commands into the top right of the card header, beside the topic', async () => {
    await open(pageOf([note('a')]));

    const top = cards()[0].querySelector('.note-head .note-head-main') as HTMLElement;
    expect(top.lastElementChild?.tagName.toLowerCase()).toBe('app-note-state-actions');
    expect(action(cards()[0], 'done').getAttribute('aria-label')).toBe('Mark "a" as done');
    expect(action(cards()[0], 'done').getAttribute('title')).toBe('Done (E or Del key)');
  });

  it('writes the chosen tab into the address, asks for that tab and shows reopen and the reason on a done note', async () => {
    await open(pageOf([note('a')]));

    (host.querySelectorAll('.state-tab')[1] as HTMLButtonElement).click();
    await settle();

    expect(router.url).toContain('state=Done');
    const list = only('/api/notes');
    expect(list.request.params.get('state')).toBe('Done');
    list.flush(pageOf([note('c', { state: 'Done', stateReason: 'DoneByYou', doneUtc: MARKED })]));
    only('/api/notes/counts').flush(COUNTS);
    await settle();
    expect(text(cards()[0].querySelector('.state-reason'))).toBe('Done by you');
    expect(action(cards()[0], 'reopen').getAttribute('title')).toBe('Reopen (R key)');
    expect(action(cards()[0], 'done')).toBeNull();
  });

  it('keeps the tab when the filters are reset', async () => {
    await open(pageOf([note('a')]), COUNTS, '/?state=Done&kind=Reply');

    (host.querySelector('.reset-filters') as HTMLButtonElement).click();
    await settle();

    expect(router.url).toContain('state=Done');
    expect(router.url).not.toContain('kind=');
    await answer(pageOf([note('a')]));
  });

  it('marks a note done: the card leaves at once, the focus moves to the next card, and the toast offers undo for 8 seconds', async () => {
    await open(pageOf([note('a'), note('b')]));
    action(cards()[0], 'done').focus();

    action(cards()[0], 'done').click();
    await settle();

    expect(topics()).toEqual(['b']);
    expect(document.activeElement).toBe(cards()[0]);
    const write = only('/api/notes/ref-a/done');
    expect(write.request.method).toBe('PUT');
    write.flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([note('b')]), counts(1, 0, 2));
    const toast = toasts.toasts()[0];
    expect([toast.textOrTpl, toast.actionText, toast.delay]).toEqual(['Done.', 'Undo', 8000]);
    expect(host.querySelector('.state-tab')?.getAttribute('aria-label')).toBe('Open, 1');
  });

  it('moves the focus to the previous card when the last card of the list leaves', async () => {
    await open(pageOf([note('a'), note('b')]));

    action(cards()[1], 'done').click();
    await settle();

    expect(document.activeElement).toBe(cards()[0]);
    only('/api/notes/ref-b/done').flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([note('a')]), counts(1, 0, 2));
  });

  it('moves the focus to the page title when the only card leaves', async () => {
    await open(pageOf([note('a')]), counts(1, 0, 0));

    action(cards()[0], 'done').click();
    await settle();

    expect(document.activeElement).toBe(host.querySelector('h1'));
    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([]), counts(0, 0, 1));
  });

  it('undo in the toast restores the note and shows it again without a confirmation', async () => {
    await markFirstDone();

    toasts.toasts()[0].action?.();
    await settle();

    const undo = only('/api/notes/ref-a/done');
    expect(undo.request.method).toBe('DELETE');
    expect(undo.request.params.get('undo')).toBe('true');
    undo.flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([note('a'), note('b')]));
    expect(topics()).toEqual(['a', 'b']);
    expect(toastTexts()).not.toContain('Reopened.');
  });

  it('keeps only the newest undo when two notes are marked done in a row', async () => {
    await markFirstDone();

    action(cards()[0], 'done').click();
    await settle();
    only('/api/notes/ref-b/done').flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([]), counts(0, 0, 3));

    expect(toastTexts()).toEqual(['Done.']);
    toasts.toasts()[0].action?.();
    await settle();
    only('/api/notes/ref-b/done').flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([note('b')]), counts(1, 0, 2));
  });

  it('puts the card back and says so when done fails, and reads the list again', async () => {
    await open(pageOf([note('a'), note('b')]));

    action(cards()[0], 'done').click();
    await settle();
    only('/api/notes/ref-a/done').flush(null, { status: 500, statusText: 'Server Error' });
    await settle();

    expect(topics()).toEqual(['a', 'b']);
    expect(toastTexts()).toEqual(['That did not work. Please try again.']);
    await answer(pageOf([note('a'), note('b')]));
  });

  it('says a note is gone when the API no longer knows it', async () => {
    await open(pageOf([note('a'), note('b')]));

    action(cards()[0], 'done').click();
    await settle();
    only('/api/notes/ref-a/done').flush(null, { status: 404, statusText: 'Not Found' });
    await settle();
    await answer(pageOf([note('b')]), counts(1, 0, 0));

    expect(topics()).toEqual(['b']);
    expect(toastTexts()).toEqual(['This note no longer exists.']);
  });

  it('marks the focused card done with E, but not with a modifier, a repeated key, while composing or while typing in a field', async () => {
    await open(pageOf([note('a'), note('b')]));
    const card = cards()[0];
    const field = document.createElement('input');
    card.appendChild(field);

    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'e', ctrlKey: true, bubbles: true }));
    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'e', metaKey: true, bubbles: true }));
    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'e', altKey: true, bubbles: true }));
    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'e', repeat: true, bubbles: true }));
    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'e', isComposing: true, bubbles: true }));
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'e', bubbles: true }));
    field.remove();
    expect(http.match((candidate) => candidate.url === '/api/notes/ref-a/done').length).toBe(0);

    card.dispatchEvent(new KeyboardEvent('keydown', { key: 'e', bubbles: true }));
    await settle();

    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([note('b')]));
  });

  it('takes a capital E (Shift or Caps Lock) for E as well', async () => {
    await open(pageOf([note('a'), note('b')]));

    cards()[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'E', shiftKey: true, bubbles: true }));
    await settle();

    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([note('b')]));
  });

  it.each<[string, string, Partial<NoteListItem>]>([
    ['/?state=All', 'done', {}],
    ['/?state=All', 'keep-open', { state: 'SteppedBack', stateReason: 'ReadInSource', sourceReadState: 'Read', sourceReadUtc: MARKED }],
    ['/', 'release', { stateReason: 'KeptOpenByYou', keptOpenUtc: MARKED }],
  ])('keeps the focus on the card in %s when the command %s leaves it there', async (url, name, overrides) => {
    await open(pageOf([note('a', overrides), note('b')]), COUNTS, url);
    action(cards()[0], name).focus();

    action(cards()[0], name).click();
    await settle();

    expect(document.activeElement).toBe(cards()[0]);
    expect(action(cards()[0], name)?.disabled ?? false).toBe(false);
    http
      .match((candidate) => candidate.url.startsWith('/api/notes/ref-a/'))
      .forEach((request) => request.flush(null, NO_CONTENT));
    await settle();
    await answer(pageOf([note('a', overrides), note('b')]));
  });

  it('says nothing for an answer that comes after the page ended', async () => {
    await open(pageOf([note('a'), note('b')]));
    action(cards()[0], 'done').click();
    await settle();

    fixture.componentInstance.open.set(false);
    await settle();
    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    await settle();

    expect(toasts.toasts()).toEqual([]);
  });

  it('does nothing on E for a done note', async () => {
    await open(pageOf([note('a', { state: 'Done', stateReason: 'DoneByYou', doneUtc: MARKED })]), COUNTS, '/?state=Done');

    cards()[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'e', bubbles: true }));
    await settle();

    expect(http.match((candidate) => candidate.url === '/api/notes/ref-a/done').length).toBe(0);
  });

  it('reopens a done note from the done tab: the card leaves the tab at once and a plain confirmation follows', async () => {
    await open(pageOf([note('a', { state: 'Done', stateReason: 'DoneByYou', doneUtc: MARKED })]), COUNTS, '/?state=Done');

    action(cards()[0], 'reopen').click();
    await settle();
    expect(cards().length).toBe(0);
    const reopen = only('/api/notes/ref-a/done');
    expect(reopen.request.method).toBe('DELETE');
    expect(reopen.request.params.has('undo')).toBe(false);
    reopen.flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([]), counts(3, 0, 0));

    expect(toastTexts()).toEqual(['Reopened.']);
    expect(toasts.toasts()[0].action).toBeUndefined();
  });

  it('marks a note Distill took out of Open itself as "Read" or "Moved" under Done, whatever its source', async () => {
    await open(
      pageOf([
        note('a', { state: 'SteppedBack', stateReason: 'ReadInSource', sourceReadState: 'Read', sourceReadUtc: MARKED }),
        note('b', { state: 'SteppedBack', stateReason: 'ReadInSource', platform: 'Slack', chatContext: 'DirectMessage', sourceReadState: 'Read', sourceReadUtc: MARKED }),
        note('c', { state: 'SteppedBack', stateReason: 'GoneFromInbox', sourceReadState: 'Gone', sourceReadUtc: MARKED }),
      ]),
      COUNTS,
      '/?state=Done',
    );

    expect(cards().map((card) => text(card.querySelector('.state-reason')))).toEqual(['Read', 'Read', 'Moved']);
    expect(cards().map((card) => action(card, 'done') !== null && action(card, 'keep-open') !== null)).toEqual([true, true, true]);
  });

  it('asks for the state SteppedBack under "read or moved" and counts the done tab with only those notes', async () => {
    await open(pageOf([note('a', { state: 'SteppedBack', stateReason: 'GoneFromInbox', sourceReadState: 'Gone', sourceReadUtc: MARKED })]), COUNTS, '/?state=Done&read=yes');

    expect(host.querySelector('.state-tab[aria-selected="true"]')?.getAttribute('aria-label')).toBe('Done, 3');
    expect(text(cards()[0].querySelector('.state-reason'))).toBe('Moved');
  });

  it('keeps a note open that Distill took out of Open itself, and confirms it', async () => {
    await open(pageOf([note('a', { state: 'SteppedBack', stateReason: 'ReadInSource', sourceReadState: 'Read', sourceReadUtc: MARKED })]), COUNTS, '/?state=Done');

    expect(text(cards()[0].querySelector('.state-reason'))).toBe('Read');
    action(cards()[0], 'keep-open').click();
    await settle();
    expect(cards().length).toBe(0);
    const keep = only('/api/notes/ref-a/kept-open');
    expect(keep.request.method).toBe('PUT');
    keep.flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([]), counts(3, 0, 1));

    expect(toastTexts()).toEqual(['Kept open.']);
  });

  it('offers the pin on every open note, also while the source read state is unknown: keeping it open leaves it in the open tab', async () => {
    await open(pageOf([note('a'), note('b')]));

    expect(cards().map((card) => action(card, 'keep-open') !== null)).toEqual([true, true]);
    expect(action(cards()[0], 'keep-open').getAttribute('aria-label')).toContain('open');
    action(cards()[0], 'keep-open').click();
    await settle();
    expect(cards().length).toBe(2);
    const keep = only('/api/notes/ref-a/kept-open');
    expect(keep.request.method).toBe('PUT');
    keep.flush(null, NO_CONTENT);
    await settle();
    await answer(pageOf([note('a', { stateReason: 'KeptOpenByYou', keptOpenUtc: MARKED }), note('b')]));

    expect(toastTexts()).toEqual(['Kept open.']);
    expect(action(cards()[0], 'keep-open')).toBeNull();
    expect(action(cards()[0], 'release').getAttribute('title')).toBe('Stop keeping open (P key)');
  });

  it('says in the tooltip of the pin that keeping a note open does not stop its deletion after 90 days', async () => {
    await open(pageOf([note('a')]));

    expect(action(cards()[0], 'keep-open').getAttribute('title')).toBe('Keep open (P key). The note is still deleted 90 days after it was written.');
  });

  it('names the 90 days of the retention above the list, in every tab', async () => {
    await open(pageOf([note('a')]));

    expect(text(host.querySelector('#notes-retention-hint'))).toBe('Notes are deleted 90 days after they were written, including done and kept-open ones.');
  });

  it('shows the reason badge of a held note and of a note kept open, and none on an ordinary open note', async () => {
    await open(
      pageOf([
        note('a', { stateReason: 'HeldByDeadline', sourceReadState: 'Read', sourceReadUtc: MARKED, deadline: '2026-12-01' }),
        note('b', { stateReason: 'KeptOpenByYou', keptOpenUtc: MARKED }),
        note('c'),
      ]),
      counts(3, 0, 0),
    );

    expect(cards().map((card) => text(card.querySelector('.state-reason')))).toEqual(['Read, deadline open', 'Kept open by you', '']);
    expect(action(cards()[1], 'release').getAttribute('title')).toBe('Stop keeping open (P key)');
  });

  it('says on a held note whose mail is no longer in the inbox that it is gone, not that it was read', async () => {
    await open(
      pageOf([
        note('a', { stateReason: 'HeldByAction', sourceReadState: 'Gone', sourceReadUtc: MARKED }),
        note('b', { stateReason: 'HeldByDeadline', sourceReadState: 'Gone', sourceReadUtc: MARKED, deadline: '2026-12-01' }),
        note('c', { stateReason: 'HeldByAction', sourceReadState: 'Read', sourceReadUtc: MARKED }),
      ]),
      counts(3, 0, 0),
    );

    expect(cards().map((card) => text(card.querySelector('.state-reason')))).toEqual([
      'No longer in the inbox, task open',
      'No longer in the inbox, deadline open',
      'Read, task open',
    ]);
  });

  it('says all is done when the open tab is empty and other tabs have notes, and asks nothing about the AI', async () => {
    await open(pageOf([]), counts(0, 0, 4));

    expect(text(host.querySelector('.empty'))).toContain('All done. Done notes, also the read, moved and deleted ones, are under "Done".');
    expect(http.match((candidate) => candidate.url.startsWith('/api/llm')).length).toBe(0);
  });

  it.each<[string, string]>([
    ['/?state=Done', 'No done notes yet.'],
  ])('has its own empty text in %s', async (url, expected) => {
    await open(pageOf([]), counts(2, 0, 0), url);

    expect(text(host.querySelector('.empty'))).toContain(expected);
  });

  it('keeps the text of the tab when the counts could not be read', async () => {
    await open(pageOf([note('a')]));

    (host.querySelectorAll('.state-tab')[1] as HTMLButtonElement).click();
    await settle();
    only('/api/notes').flush(pageOf([]));
    only('/api/notes/counts').flush(null, { status: 500, statusText: 'Server Error' });
    await settle();

    expect(text(host.querySelector('.empty'))).toContain('No done notes yet.');
  });

  it('removes the undo toast when the page ends, so an undo never runs without its page', async () => {
    await markFirstDone();
    expect(toasts.toasts().length).toBe(1);

    fixture.componentInstance.open.set(false);
    await settle();

    expect(toasts.toasts()).toEqual([]);
  });

  it('asks for notes received more than 7 days ago with one instant, in the list and the counts', async () => {
    await open(pageOf([note('a')]), COUNTS, '/?older=7');

    (host.querySelectorAll('.state-tab')[2] as HTMLButtonElement).click();
    await settle();

    const expected = new Date(TODAY_LOCAL_MS - 7 * MILLISECONDS_PER_DAY).toISOString();
    const list = only('/api/notes');
    const shown = only('/api/notes/counts');
    expect(list.request.params.get('receivedBefore')).toBe(expected);
    expect(shown.request.params.get('receivedBefore')).toBe(expected);
    list.flush(pageOf([note('a')]));
    shown.flush(COUNTS);
    await settle();
  });

  it('keeps the pagination instead of the empty text when the last card of a later page leaves, and then shows the last page', async () => {
    const many = (items: readonly NoteListItem[], totalCount: number, page: number): PagedList<NoteListItem> => ({ items, totalCount, page, pageSize: 50 });
    await open(many([note('a')], 51, 1), counts(51, 0, 0));
    const links = Array.from(host.querySelectorAll('ngb-pagination a.page-link'));
    (links.find((link) => text(link) === '2') as HTMLElement).click();
    await settle();
    only('/api/notes').flush(many([note('z')], 51, 2));
    await settle();

    action(cards()[0], 'done').click();
    await settle();

    expect(cards().length).toBe(0);
    expect(host.querySelector('.empty')).toBeNull();
    expect(host.querySelector('app-simple-pagination')).not.toBeNull();
    only('/api/notes/ref-z/done').flush(null, NO_CONTENT);
    await settle();
    only('/api/notes').flush(many([], 50, 2));
    await settle();
    const last = only('/api/notes');
    expect(last.request.params.get('page')).toBe('1');
    last.flush(many([note('a')], 50, 1));
    only('/api/notes/counts').flush(counts(50, 0, 1));
    await settle();

    expect(topics()).toEqual(['a']);
    expect(host.querySelector('.empty')).toBeNull();
  });

  describe('mark all shown done', () => {
    const markAll = (): HTMLButtonElement => host.querySelector('.mark-all-shown') as HTMLButtonElement;
    const dialogText = (): string => text(document.querySelector('ngb-modal-window .modal-body'));
    const confirmButton = (): HTMLButtonElement => document.querySelector('ngb-modal-window .modal-footer .btn-danger') as HTMLButtonElement;
    const cancelButton = (): HTMLButtonElement => document.querySelector('ngb-modal-window .modal-footer .cancel-btn') as HTMLButtonElement;
    const openDialog = async (): Promise<void> => {
      markAll().click();
      await renderAll(fixture);
    };
    const confirm = async (): Promise<void> => {
      confirmButton().click();
      await renderAll(fixture);
    };

    it('is an icon named with the count; it asks with that count, sends exactly that target and says how many', async () => {
      await open(pageOf([note('a'), note('b')]), COUNTS, '/?older=7');

      expect(markAll().getAttribute('title')).toBe('Mark all shown as done (2)');
      expect(markAll().getAttribute('aria-label')).toBe('Mark all shown as done (2)');
      expect(markAll().querySelector('svg[aria-hidden="true"]')).not.toBeNull();
      expect(text(markAll())).toBe('');
      await openDialog();
      expect(dialogText()).toBe('Mark 2 notes as done? You can reopen each one.');
      await confirm();

      const bulk = only('/api/notes/done');
      expect(bulk.request.body).toEqual({
        filter: {
          minImportance: null,
          kind: null,
          accountId: null,
          hasDeadline: null,
          search: null,
          receivedBefore: new Date(TODAY_LOCAL_MS - 7 * MILLISECONDS_PER_DAY).toISOString(),
          state: 'Open',
        },
        count: 2,
        listedAtUtc: LISTED,
        digest: OPEN_DIGEST,
      });
      bulk.flush({ marked: 2 });
      await settle();
      await answer(pageOf([]), counts(0, 0, 3));
      expect(toastTexts()).toEqual(['2 notes marked as done.']);
    });

    it('uses the sentences for exactly one note', async () => {
      await open(pageOf([note('a')]), counts(1, 0, 0));

      await openDialog();
      expect(dialogText()).toBe('Mark 1 note as done? You can reopen it.');
      await confirm();
      only('/api/notes/done').flush({ marked: 1 });
      await settle();
      await answer(pageOf([]), counts(0, 0, 1));

      expect(toastTexts()).toEqual(['1 note marked as done.']);
    });

    it('asks again with the new number when the list changed meanwhile, and sends the new values only after that answer', async () => {
      await open(pageOf([note('a'), note('b')]));

      await openDialog();
      await confirm();
      only('/api/notes/done').flush(null, { status: 409, statusText: 'Conflict' });
      await settle();
      await answer(pageOf([note('a'), note('b'), note('c')]), { ...counts(3, 0, 1), openDigest: OTHER_OPEN_DIGEST });
      await renderAll(fixture);

      expect(dialogText()).toBe('The list has changed meanwhile. Mark 3 notes as done now? You can reopen each one.');
      expect(http.match((candidate) => candidate.url === '/api/notes/done').length).toBe(0);
      await confirm();
      const again = only('/api/notes/done');
      expect([again.request.body.count, again.request.body.digest]).toEqual([3, OTHER_OPEN_DIGEST]);
      again.flush({ marked: 3 });
      await settle();
      await answer(pageOf([]), counts(0, 0, 4));
      expect(toastTexts()).toEqual(['3 notes marked as done.']);
    });

    it('says the list changed when the new counts cannot be read', async () => {
      await open(pageOf([note('a'), note('b')]));

      await openDialog();
      await confirm();
      only('/api/notes/done').flush(null, { status: 409, statusText: 'Conflict' });
      await settle();
      only('/api/notes').flush(pageOf([note('a'), note('b')]));
      only('/api/notes/counts').flush(null, { status: 500, statusText: 'Server Error' });
      await renderAll(fixture);

      expect(toastTexts()).toEqual(['The list has changed meanwhile. Check it and try again.']);
      expect(document.querySelector('ngb-modal-window')).toBeNull();
    });

    it('says that it did not work on another failure', async () => {
      await open(pageOf([note('a'), note('b')]));

      await openDialog();
      await confirm();
      only('/api/notes/done').flush(null, { status: 500, statusText: 'Server Error' });
      await settle();
      await answer(pageOf([note('a'), note('b')]));

      expect(toastTexts()).toEqual(['That did not work. Please try again.']);
    });

    it('sends nothing when the filter changed while the question was open, and offers the command again from the new counts', async () => {
      await open(pageOf([note('a'), note('b')]));

      await openDialog();
      await router.navigateByUrl('/?kind=Reply');
      await settle();
      await answer(pageOf([note('a')]), counts(1, 0, 0));
      await confirm();

      expect(http.match((candidate) => candidate.url === '/api/notes/done').length).toBe(0);
      expect(markAll().getAttribute('aria-disabled')).toBeNull();
      expect(markAll().getAttribute('title')).toBe('Mark all shown as done (1)');
    });

    it('sends nothing when the question is cancelled, and offers the command again', async () => {
      await open(pageOf([note('a'), note('b')]));

      await openDialog();
      expect(markAll().getAttribute('aria-disabled')).toBe('true');
      cancelButton().click();
      await renderAll(fixture);

      expect(http.match((candidate) => candidate.url === '/api/notes/done').length).toBe(0);
      expect(markAll().getAttribute('aria-disabled')).toBeNull();
    });

    it('is disabled and asks nothing while the list and the counts load', async () => {
      await open(pageOf([note('a'), note('b')]), COUNTS, '/?kind=Reply');

      (host.querySelector('.reset-filters') as HTMLButtonElement).click();
      await settle();
      expect(markAll().getAttribute('aria-disabled')).toBe('true');
      expect(markAll().getAttribute('title')).toBe('Mark all shown as done');
      markAll().click();
      await renderAll(fixture);

      expect(document.querySelector('ngb-modal-window')).toBeNull();
      await answer(pageOf([]), counts(2, 0, 1));
    });

    it.each<[string]>([['/?state=Done'], ['/?state=All'], ['/?state=Done&read=yes']])('is not offered in %s', async (url) => {
      await open(pageOf([note('a', { state: 'Done', stateReason: 'DoneByYou', doneUtc: MARKED })]), COUNTS, url);

      expect(host.querySelector('.mark-all-shown')).toBeNull();
    });
  });

  describe('the open command in every tab', () => {
    const SLACK_LINK = 'https://team.slack.com/archives/D1/p1';
    const withLink = (topic: string, state: NoteListItem['state']): NoteListItem =>
      note(topic, { state, platform: 'Slack', chatContext: 'DirectMessage', openUrl: SLACK_LINK, openLinkKind: 'Exact', openVia: 'Direct' });
    const outlook = (topic: string, state: NoteListItem['state']): NoteListItem => note(topic, { state, openLinkKind: 'Exact', openVia: 'OnRequest' });

    it.each(['Open', 'Done', 'All'] as const)('shows the open command of a linked note, an Outlook note and none for a plain mail in the tab %s', async (tab) => {
      const state: NoteListItem['state'] = tab === 'All' ? 'Open' : tab;
      await open(pageOf([withLink('slack', state), outlook('outlook', state), note('plain', { state })]), COUNTS, `/?state=${tab}`);

      const [slack, microsoft, plain] = cards();
      expect(slack.querySelector('.note-foot a.btn-primary.open-original-link')?.getAttribute('href')).toBe(SLACK_LINK);
      expect(microsoft.querySelector('.note-foot button.open-original-link')).not.toBeNull();
      expect(plain.querySelector('.note-foot')).toBeNull();
      expect(plain.querySelector('.open-original-link')).toBeNull();
    });
  });
});
