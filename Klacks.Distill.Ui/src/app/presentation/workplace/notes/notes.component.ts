// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The notes page: the distilled notes as cards. A card's header starts with the account's icon in a large size, beside it
 * the topic as the title (larger than every text in the body), below it the account name and the short received time, then
 * importance, kind, "without AI" and deadline; the body holds sender, gist, what is expected and the reason for the rating;
 * the open link is an icon-only primary button at the bottom right (commands are icons; its name and tooltip say where it
 * opens). The page offers filters for importance, kind, account and deadline, an order and paging. A chat note
 * names who wrote ("someone" when the name is empty, never the raw user id) and the kind of conversation with its label
 * ("a conversation" when it is empty), is marked "without AI" when a fixed rule made it, and shows its gist by the kind
 * the API gives (gistKind): a summary as it is, the start of the other person's message as a labelled quotation in the
 * quotation marks of the language, Distill's own sentence as a labelled notice without quotation marks, and a label value
 * of a message without text as its translated label (one of the eight known values, otherwise the label "other", never the
 * raw value). A kind this UI does not know is shown like a summary. The open command of a note is the shared NoteOpenButtonComponent (the
 * foot of the card shows it only when the note has an open action). An account name that is only a raw Slack team id is never shown (see accountName). Every text of a
 * note is shown as plain text, never as HTML. A past deadline says "overdue" and today's says "today" in words, compared
 * with the browser's local calendar day (CLOCK). State and requests live in the page service, which ends with the page.
 * A page change brings the top of the page into view, so the new page starts at its first note. When the list is empty
 * and nothing is filtered, the page reads the AI settings once and says in one line, with a link, when the default model
 * cannot write notes. The filters live in the filter menu, which the page shows in the top bar (HeaderSlotService) while
 * it is open. Filters and order live in the query parameters of the address (see noteFilterFromQuery), next to the search
 * term "q" of the header search: the page asks with what the address holds and asks again on page 1 when it changes; a
 * change in the menu only writes the address, replacing the history entry. The filter, tab and order are remembered for the
 * session (NotesFilterMemoryService, memory only): an address without any of them (the menu link, coming back from another page)
 * gets the remembered ones before the first request, so the page asks once; an address that names any of them wins. "Reset filters" removes every filter and "q",
 * and keeps the order. Each card starts with a header band: the account with its icon (the default of the kind while the
 * account list is not there) and the received time in short form (the full time as tooltip and for screen readers) with
 * the open link, below them importance, kind, "without AI" and the deadline. The "App" badge stands next to the sender. A WhatsApp or
 * Signal note may carry a notice of the API (the sender restricted the preview, a disappearing or view-once message, or the sender
 * deleted it for everyone), shown as one plain sentence below the gist; "None" and a value this UI does not know show nothing.
 * The state of a note has three tabs above the list (Open, Done, All; Done also holds the notes Distill took out of Open itself,
 * marked "read" or "moved"), with their counts (NoteStateTabsComponent; the
 * tab lives in the address as "state" and is not a filter, so "reset filters" keeps it), a reason badge among the badges of
 * the header and the state commands as icons in the top right of the header (NoteStateActionsComponent); before them
 * a mail note with a genuine sender address offers "Solche nicht mehr in Distill" (NoteHideSenderCommandComponent); the page opens its dialog
 * (HideSenderDialogComponent) with its own injector, so a recheck that takes the card away does not close it, and marks the note
 * done on the same way as "Erledigt" when the dialog asks for it (its undo toast then names both, so one message shows). "Erledigt" hides
 * the card at once, moves the focus to the next card (else the previous one, else the page title) and offers "Rückgängig"
 * for 8 seconds (the undo only clears "done" and restores the exact earlier state without a confirmation toast, an explicit "reopen" also keeps a note read
 * or moved in its source open); only the newest undo stays. An action that leaves the card in its tab gives the focus to that card.
 * The card list is one Tab stop with an active card and is operated by keyboard (NoteCardFocusDirective): the arrow keys, Home and
 * End move between the cards; Enter on a card moves the focus to its open command (NoteOpenButtonComponent.focusControl), and a second Enter is
 * the browser's own activation of that link or button (a trusted click, which the vault extension needs); Esc on a command
 * of a card gives the focus back to the card; E is "Erledigt", R
 * brings a done or read/moved note back to Open and P keeps a note open or stops it (noteActionForKey: only what the card's own
 * commands offer, never while typing in a field, while composing, on a repeated key or with Ctrl, Alt or Meta). "?" anywhere on
 * the page, outside a field and while no dialog is open, shows the shortcuts (NoteShortcutsDialogComponent).
 * A failed action puts the card back and says so; a note that is gone says so;
 * every answer reads the list and the counts again; an answer that comes after the page ended says nothing. The empty text
 * says whether there are no notes at all (only then is the AI readiness checked), everything is done, a tab is empty, or
 * nothing matches the filter; it shows only when the list has no note at all or the first page is empty, otherwise the
 * pagination stays. The undo toast ends with the page. The page selection (SimplePaginationComponent) stands at the end of the title row
 * of the sticky block, so it stays in view while the list scrolls, and is not repeated under the list; it is there only while there
 * is more than one page, and the row keeps its height without it. A page change reads the page and scrolls the list to its start; the
 * focus stays on the page selection.
 * The title, the state tabs and the mark-all command stay at the top of the scrolling main area (a sticky block with the colour of
 * the workplace, so the cards do not shine through; the tabs themselves are transparent). Its height is measured and written as
 * the variable --notes-sticky-height on the page, so a card brought into view by the keyboard stops below the block, not under it.
 * "Mark all shown done" is an icon (two check marks) at the end of the tab row, only in the Open tab.
 * Its tooltip and accessible name carry the count; it is disabled while the page service offers no target (counts or list
 * loading, a write pending) or a question is open. A click asks for confirmation with the count of exactly that target and,
 * on confirm, sends exactly that target with the filter it was computed for; when the filter changed while the question was
 * open, nothing is sent and the page offers the command again from the current counts. When the list changed meanwhile, the
 * page asks again with the new number (or says the list changed when there is no new number); success and failure are
 * toasts. There is no undo of a bulk.
 * A requested card (a point of the briefing, NoteFocusRequestDirective) that is not on the shown page makes the page read the page
 * that holds it (NotesPageService.showPageOf); the card the owner jumped to keeps an outline until another card gets the focus.
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  OnInit,
  signal,
  TemplateRef,
  untracked,
  viewChild,
  viewChildren,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { skip } from 'rxjs';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { NoteWritingReadinessService } from '../../../application/ai-settings/note-writing-readiness.service';
import { MarkShownDoneResult } from '../../../application/notes/mark-shown-done-result.type';
import { NoteActionResult } from '../../../application/notes/note-action-result.type';
import { NotesPageService } from '../../../application/notes/notes-page.service';
import { BriefingOpenCommandComponent } from '../../surface/briefing/briefing-open-command.component';
import { NoteFocusRequestDirective } from './keyboard/note-focus-request.directive';
import { NotesFilterMemoryService } from '../../../application/notes/notes-filter-memory.service';
import { CLOCK } from '../../../application/polling/clock.token';
import { LanguageService } from '../../../application/preferences/language.service';
import { HttpStatus } from '../../../domain/constants/http-status.constants';
import { BULK_DONE_STATE, NOTE_ACTION_DONE, NOTE_ACTION_KEEP_OPEN, NOTE_ACTION_REOPEN, NOTE_RETENTION_DAYS } from '../../../domain/constants/note-state.constants';
import { FIRST_PAGE } from '../../../domain/constants/paging.constants';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { listedAccountName } from '../../../domain/helpers/account-name.helper';
import { isChatMessage } from '../../../domain/helpers/chat-message.helper';
import { noteSourceKind } from '../../../domain/helpers/note-source-kind.helper';
import { importanceClassOf } from '../../../domain/helpers/importance-class.helper';
import { deadlineState } from '../../../domain/helpers/deadline-state.helper';
import {
  hasActiveNoteFilter,
  NOTE_FILTER_RESET_QUERY,
  hasNoteFilterInQuery,
  noteFilterFromQuery,
  noteFilterQuery,
  noteStateQuery,
  readOrMovedApplies,
  QueryValues,
  sameNoteFilter,
} from '../../../domain/helpers/note-filter-query.helper';
import { noteActionForKey } from '../../../domain/helpers/note-key-action.helper';
import { leavesStateTab, noteActionsFor } from '../../../domain/helpers/note-state-action.helper';
import { notifyPreviewLabelKey } from '../../../domain/helpers/notify-preview.helper';
import { hasOpenControl } from '../../../domain/helpers/note-open-link.helper';
import { offersHideSender } from '../../../domain/helpers/sender-block-offer.helper';
import { BulkDoneTarget } from '../../../domain/models/notes/bulk-done-target.interface';
import { DeadlineState } from '../../../domain/models/notes/deadline-state.type';
import { NoteAction } from '../../../domain/models/notes/note-action.type';
import { NoteFilterChange } from '../../../domain/models/notes/note-filter-selection.type';
import { NoteListFilter } from '../../../domain/models/notes/note-list-filter.interface';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { NoteStateTab } from '../../../domain/models/notes/note-state-tab.type';
import { AccountIconComponent } from '../../icons/account-icon/account-icon.component';
import { IconDoubleCheckComponent } from '../../icons/icon-double-check.component';
import { ChatOriginComponent } from '../../shared/chat-origin/chat-origin.component';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { NoteOpenButtonComponent } from '../../shared/note-open-button/note-open-button.component';
import { NoteWritingHintComponent } from '../../shared/note-writing-hint/note-writing-hint.component';
import { CalendarDatePipe } from '../../shared/pipes/calendar-date.pipe';
import { ShownAccountNamePipe } from '../../shared/pipes/shown-account-name.pipe';
import { ShortTimestampPipe } from '../../shared/pipes/short-timestamp.pipe';
import { TimestampPipe } from '../../shared/pipes/timestamp.pipe';
import { SimplePaginationComponent } from '../../shared/simple-pagination/simple-pagination.component';
import { HeaderSlotService } from '../../surface/header/header-slot.service';
import { Toast } from '../../toast/toast.interface';
import { ToastService } from '../../toast/toast.service';
import { DEADLINE_KEYS } from './deadline-keys.constants';
import { HideSenderResult } from './hide-sender/hide-sender-result.interface';
import { HideSenderDialogComponent } from './hide-sender/hide-sender-dialog.component';
import { NoteHideSenderCommandComponent } from './hide-sender/note-hide-sender-command.component';
import { HIDE_SENDER_DIALOG_TITLE_ID, HIDE_SENDER_DONE_TOAST_KEY, HIDE_SENDER_MARKED_DONE_TOAST_KEY, SERVICE_VERIFIED } from './hide-sender/hide-sender.constants';
import { FALLBACK_GIST_DISPLAY, GIST_DISPLAYS, OTHER_CONTENT_LABEL_KEY } from './gist-display.constants';
import { GistDisplay } from './gist-display.type';
import { NotesFilterMenuComponent } from './notes-filter-menu/notes-filter-menu.component';
import { NOTE_KIND_KEYS, UNKNOWN_NOTE_KIND_KEY } from './note-kind-keys.constants';
import { NOTE_NOTICE_KEYS } from './note-notice-keys.constants';
import { NoteStateActionsComponent } from './note-state-actions/note-state-actions.component';
import {
  BULK_CHANGED_TOAST_KEY,
  BULK_COMMAND_IDLE_KEY,
  BULK_COMMAND_KEY,
  BULK_CONFIRM_KEY,
  BULK_DONE_ONE_TOAST_KEY,
  BULK_DONE_TOAST_KEY,
  BULK_QUESTION_CHANGED_KEY,
  BULK_QUESTION_CHANGED_ONE_KEY,
  BULK_QUESTION_KEY,
  BULK_QUESTION_ONE_KEY,
  BULK_TITLE_KEY,
  DONE_TOAST_KEY,
  EMPTY_FILTERED_KEY,
  EMPTY_KEY,
  EMPTY_STATE_KEYS,
  FAILED_TOAST_KEY,
  GONE_TOAST_KEY,
  KEPT_OPEN_TOAST_KEY,
  NOTE_STATE_PANEL_ID,
  noteStateTabId,
  RELEASED_TOAST_KEY,
  REOPENED_TOAST_KEY,
  UNDO_ACTION_KEY,
  UNDO_TOAST_DELAY_MS,
} from './note-state-keys.constants';
import { noteStateReasonKey } from './note-state-reason-key.helper';
import { NoteStateTabsComponent } from './note-state-tabs/note-state-tabs.component';
import { NoteCardFocusDirective } from './keyboard/note-card-focus.directive';
import { NoteCardCommand } from './keyboard/note-card-command.interface';
import { isShortcutsHelpKey } from './keyboard/note-key-event.helper';
import { NOTE_CARD_KEY_SHORTCUTS, NOTE_OPEN_COMMAND, NOTE_SHORTCUTS_DIALOG_TITLE_ID } from './keyboard/note-shortcut-keys.constants';
import { NoteShortcutsDialogComponent } from './keyboard/note-shortcuts-dialog/note-shortcuts-dialog.component';
import { isTypingTarget } from './typing-target.helper';

const NOTE_ACCOUNT_ICON_SIZE = 32;
const STICKY_HEIGHT_VARIABLE = '--notes-sticky-height';
const CARD_ID_PREFIX = 'note-card-';
const TOPIC_ID_PREFIX = 'note-topic-';
const cardIdOf = (messageRefId: string): string => `${CARD_ID_PREFIX}${messageRefId}`;

@Component({
  selector: 'app-notes',
  imports: [
    TranslateModule,
    BriefingOpenCommandComponent,
    NoteFocusRequestDirective,
    SimplePaginationComponent,
    TimestampPipe,
    ShortTimestampPipe,
    CalendarDatePipe,
    NoteWritingHintComponent,
    ChatOriginComponent,
    ShownAccountNamePipe,
    NotesFilterMenuComponent,
    AccountIconComponent,
    NoteOpenButtonComponent,
    NoteStateTabsComponent,
    NoteStateActionsComponent,
    NoteHideSenderCommandComponent,
    IconDoubleCheckComponent,
    NoteCardFocusDirective,
  ],
  providers: [NotesPageService, NoteWritingReadinessService],
  templateUrl: './notes.component.html',
  styleUrl: './notes.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'onPageKeydown($event)' },
})
export class NotesComponent implements OnInit {
  protected readonly notes = inject(NotesPageService);
  private readonly readiness = inject(NoteWritingReadinessService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly filterMemory = inject(NotesFilterMemoryService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly headerSlot = inject(HeaderSlotService);
  private readonly notesPage = viewChild.required<ElementRef<HTMLElement>>('notesPage');
  private readonly filterMenu = viewChild.required<TemplateRef<unknown>>('filterMenu');
  protected readonly language = inject(LanguageService).language;

  private readonly clock = inject(CLOCK);
  protected readonly now = this.clock();
  protected readonly accountIconSize = NOTE_ACCOUNT_ICON_SIZE;
  protected readonly deadlineKeys = DEADLINE_KEYS;
  protected readonly firstPage = FIRST_PAGE;
  protected readonly panelId = NOTE_STATE_PANEL_ID;
  protected readonly retentionParams = { days: NOTE_RETENTION_DAYS };
  protected readonly activeTabId = computed(() => noteStateTabId(this.notes.filter().state));

  protected readonly filtersActive = computed(() => hasActiveNoteFilter(this.notes.filter()));

  private readonly injector = inject(Injector);
  private readonly translate = inject(TranslateService);
  private readonly toast = inject(ToastService);
  private readonly notesTitle = viewChild.required<ElementRef<HTMLElement>>('notesTitle');
  private readonly stickyHead = viewChild.required<ElementRef<HTMLElement>>('stickyHead');
  private readonly openButtons = viewChildren(NoteOpenButtonComponent);
  protected readonly cardKeyShortcuts = NOTE_CARD_KEY_SHORTCUTS;
  private actionToast: Toast | null = null;
  private destroyed = false;
  private readonly modal = inject(NgbModal);
  private readonly askingState = signal(false);

  protected readonly bulkCommandKey = BULK_COMMAND_KEY;
  protected readonly bulkCommandIdleKey = BULK_COMMAND_IDLE_KEY;
  protected readonly bulkOffered = computed(() => this.notes.filter().state === BULK_DONE_STATE);
  protected readonly readOrMovedShown = computed(() => readOrMovedApplies(this.notes.filter()));
  protected readonly bulkDisabled = computed(() => this.notes.bulkTarget() === null || this.askingState());

  protected readonly emptyKey = computed(() => {
    if (this.filtersActive()) return EMPTY_FILTERED_KEY;
    if (this.notes.noNotesAtAll()) return EMPTY_KEY;
    return EMPTY_STATE_KEYS[this.notes.filter().state];
  });

  constructor() {
    effect(() => {
      const emptyWithoutFilter = this.notes.noNotesAtAll() && !this.filtersActive() && !this.notes.loading();
      if (emptyWithoutFilter) untracked(() => this.readiness.check());
    });
    let shownMenu: TemplateRef<unknown> | null = null;
    effect(() => {
      const template = this.filterMenu();
      shownMenu = template;
      untracked(() => this.headerSlot.show(template));
    });
    afterNextRender(() => this.publishStickyHeight());
    this.destroyRef.onDestroy(() => {
      this.destroyed = true;
      this.toast.remove(this.actionToast ?? undefined);
      if (shownMenu) this.headerSlot.clear(shownMenu);
    });
  }

  ngOnInit(): void {
    this.notes.loadAccounts();
    const restored = this.restoreRememberedFilter();
    this.route.queryParamMap
      .pipe(skip(restored ? 1 : 0), takeUntilDestroyed(this.destroyRef))
      .subscribe((params) => {
        const selection = noteFilterFromQuery((name) => params.get(name));
        this.filterMemory.remember(selection);
        this.notes.select(selection);
      });
  }

  private publishStickyHeight(): void {
    if (typeof ResizeObserver === 'undefined') return;
    const page = this.notesPage().nativeElement;
    const head = this.stickyHead().nativeElement;
    const observer = new ResizeObserver(() => page.style.setProperty(STICKY_HEIGHT_VARIABLE, `${head.offsetHeight}px`));
    observer.observe(head);
    this.destroyRef.onDestroy(() => observer.disconnect());
  }

  protected deadlineState(deadline: string): DeadlineState {
    return deadlineState(deadline, this.clock());
  }

  protected isChat(note: NoteListItem): boolean {
    return isChatMessage(note.platform, note.chatContext);
  }

  protected noticeKey(note: NoteListItem): string | null {
    return Object.hasOwn(NOTE_NOTICE_KEYS, note.notice) ? (NOTE_NOTICE_KEYS[note.notice] ?? null) : null;
  }

  protected kindKey(note: NoteListItem): string {
    return Object.hasOwn(NOTE_KIND_KEYS, note.kind) ? NOTE_KIND_KEYS[note.kind] : UNKNOWN_NOTE_KIND_KEY;
  }

  protected gistDisplay(note: NoteListItem): GistDisplay {
    return Object.hasOwn(GIST_DISPLAYS, note.gistKind) ? GIST_DISPLAYS[note.gistKind] : FALLBACK_GIST_DISPLAY;
  }

  protected contentLabelKey(note: NoteListItem): string {
    return notifyPreviewLabelKey(note.gist, note.withoutAi) ?? OTHER_CONTENT_LABEL_KEY;
  }

  protected hasOpenAction(note: NoteListItem): boolean {
    return hasOpenControl(note, this.noteInstanceHost(note));
  }

  protected noteInstanceHost(note: NoteListItem): string | null {
    return this.notes.accounts().find((account) => account.id === note.sourceAccountId)?.host ?? null;
  }

  protected noteAccountName(note: NoteListItem): string | null {
    return listedAccountName(this.notes.accounts(), note.sourceAccountId, note.sourceAccountName, this.isChat(note));
  }

  protected noteIconKey(note: NoteListItem): string | null {
    return this.notes.accounts().find((account) => account.id === note.sourceAccountId)?.iconKey ?? null;
  }

  protected noteKind(note: NoteListItem): SourceKind {
    return this.notes.accounts().find((account) => account.id === note.sourceAccountId)?.kind ?? noteSourceKind(note.platform, note.chatContext);
  }

  protected importanceClass(importance: number): string {
    return importanceClassOf(importance);
  }

  protected choose(change: NoteFilterChange): void {
    this.writeQuery(noteFilterQuery(change));
  }

  protected changePage(page: number): void {
    this.notes.changePage(page);
    const top = this.notesPage().nativeElement;
    if (typeof top.scrollIntoView === 'function') top.scrollIntoView({ block: 'start' });
  }

  protected resetFilters(): void {
    this.writeQuery(NOTE_FILTER_RESET_QUERY);
  }

  protected chooseState(state: NoteStateTab): void {
    this.writeQuery(noteFilterQuery({ state }));
  }

  protected cardId(note: NoteListItem): string {
    return cardIdOf(note.messageRefId);
  }

  protected positionOf(index: number): number {
    const filter = this.notes.filter();
    return (filter.page - FIRST_PAGE) * filter.pageSize + index + 1;
  }

  protected topicId(note: NoteListItem): string {
    return `${TOPIC_ID_PREFIX}${note.messageRefId}`;
  }

  protected offersHideSender(note: NoteListItem): boolean {
    return offersHideSender(note);
  }

  protected askHideSender(note: NoteListItem): void {
    if (this.askingState()) return;
    const dialog = openGuardedDialog(this.modal, HideSenderDialogComponent, {
      injector: this.injector,
      titleId: HIDE_SENDER_DIALOG_TITLE_ID,
      configure: (hide) =>
        hide.configure({
          messageRefId: note.messageRefId,
          senderAddress: note.senderAddress,
          offersDone: noteActionsFor(note).includes(NOTE_ACTION_DONE),
          knownService: note.knownServiceDomain === true,
          senderVerified: note.serviceAuthenticity === SERVICE_VERIFIED,
        }),
    });
    this.askingState.set(true);
    dialog.result.then(
      (result: HideSenderResult) => {
        this.askingState.set(false);
        if (result.markDone) this.act(note, NOTE_ACTION_DONE, false, HIDE_SENDER_MARKED_DONE_TOAST_KEY);
        else this.toast.showSuccess(this.translate.instant(HIDE_SENDER_DONE_TOAST_KEY));
      },
      () => this.askingState.set(false),
    );
  }

  protected reasonKey(note: NoteListItem): string | null {
    return noteStateReasonKey(note);
  }

  protected onCardCommand({ note, command }: NoteCardCommand): void {
    if (command === NOTE_OPEN_COMMAND) {
      this.openButtons()
        .find((button) => button.note().messageRefId === note.messageRefId)
        ?.focusControl();
      return;
    }
    const action = noteActionForKey(note, command);
    if (action !== null) this.act(note, action);
  }

  protected onPageKeydown(event: KeyboardEvent): void {
    if (!isShortcutsHelpKey(event) || isTypingTarget(event.target) || this.modal.hasOpenModals()) return;
    event.preventDefault();
    openGuardedDialog(this.modal, NoteShortcutsDialogComponent, { injector: this.injector, titleId: NOTE_SHORTCUTS_DIALOG_TITLE_ID });
  }

  protected act(note: NoteListItem, action: NoteAction, undo = false, doneKey = DONE_TOAST_KEY): void {
    if (this.notes.busy().has(note.messageRefId)) return;
    const leaves = !undo && leavesStateTab(noteStateQuery(this.notes.filter()), action);
    const focusTarget = leaves ? this.neighbourOf(note) : note.messageRefId;
    this.notes.act(note, action, undo).subscribe((result) => this.afterAct(note, action, result, undo, doneKey));
    this.focusAfterRender(focusTarget);
  }

  private neighbourOf(note: NoteListItem): string | null {
    const items = this.notes.items();
    const index = items.findIndex((item) => item.messageRefId === note.messageRefId);
    return (items[index + 1] ?? items[index - 1])?.messageRefId ?? null;
  }

  private focusAfterRender(messageRefId: string | null): void {
    afterNextRender(
      () => {
        const card = messageRefId === null ? null : this.notesPage().nativeElement.querySelector<HTMLElement>(`#${cardIdOf(messageRefId)}`);
        (card ?? this.notesTitle().nativeElement).focus();
      },
      { injector: this.injector },
    );
  }

  private afterAct(note: NoteListItem, action: NoteAction, result: NoteActionResult, undo: boolean, doneKey: string): void {
    if (this.destroyed) return;
    if (result.kind === 'gone') {
      this.toast.showError(this.translate.instant(GONE_TOAST_KEY));
      return;
    }
    if (result.kind === 'failed') {
      if (result.status !== HttpStatus.UNAUTHORIZED) this.toast.showError(this.translate.instant(FAILED_TOAST_KEY));
      return;
    }
    if (action === NOTE_ACTION_DONE) {
      this.showUndoToast(() => this.act(note, NOTE_ACTION_REOPEN, true), doneKey);
      return;
    }
    if (undo) return;
    this.toast.showSuccess(this.translate.instant(this.confirmationKeyOf(action)));
  }

  private confirmationKeyOf(action: NoteAction): string {
    if (action === NOTE_ACTION_REOPEN) return REOPENED_TOAST_KEY;
    return action === NOTE_ACTION_KEEP_OPEN ? KEPT_OPEN_TOAST_KEY : RELEASED_TOAST_KEY;
  }

  private showUndoToast(undo: () => void, doneKey: string): void {
    this.toast.remove(this.actionToast ?? undefined);
    this.actionToast = this.toast.showAction(this.translate.instant(doneKey), this.translate.instant(UNDO_ACTION_KEY), undo, UNDO_TOAST_DELAY_MS);
  }

  protected confirmMarkAllShown(): void {
    const target = this.notes.bulkTarget();
    if (target === null || this.askingState()) return;
    this.askMarkAllShown(target, false);
  }

  private askMarkAllShown(target: BulkDoneTarget, changed: boolean): void {
    const filter = this.notes.filter();
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({ titleKey: BULK_TITLE_KEY, message: this.bulkQuestion(target.count, changed), confirmKey: BULK_CONFIRM_KEY }),
    });
    this.askingState.set(true);
    dialog.result.then(
      () => this.markAllShown(target, filter),
      () => this.askingState.set(false),
    );
  }

  private bulkQuestion(count: number, changed: boolean): string {
    if (count === 1) return this.translate.instant(changed ? BULK_QUESTION_CHANGED_ONE_KEY : BULK_QUESTION_ONE_KEY);
    return this.translate.instant(changed ? BULK_QUESTION_CHANGED_KEY : BULK_QUESTION_KEY, { count });
  }

  private markAllShown(target: BulkDoneTarget, filter: NoteListFilter): void {
    if (!sameNoteFilter(filter, this.notes.filter())) {
      this.askingState.set(false);
      return;
    }
    this.notes.markShownDone(target, filter).subscribe((result) => {
      this.askingState.set(false);
      this.afterMarkAllShown(result);
    });
  }

  private afterMarkAllShown(result: MarkShownDoneResult): void {
    if (this.destroyed) return;
    if (result.kind === 'marked') {
      this.toast.showSuccess(
        result.marked === 1 ? this.translate.instant(BULK_DONE_ONE_TOAST_KEY) : this.translate.instant(BULK_DONE_TOAST_KEY, { count: result.marked }),
      );
      return;
    }
    if (result.kind === 'changed') {
      if (result.target === null) this.toast.showError(this.translate.instant(BULK_CHANGED_TOAST_KEY));
      else this.askMarkAllShown(result.target, true);
      return;
    }
    if (result.status !== HttpStatus.UNAUTHORIZED) this.toast.showError(this.translate.instant(FAILED_TOAST_KEY));
  }

  private restoreRememberedFilter(): boolean {
    const address = this.route.snapshot.queryParamMap;
    const remembered = this.filterMemory.recall();
    if (remembered === null || hasNoteFilterInQuery((name) => address.get(name))) return false;
    this.notes.select(noteFilterFromQuery((name) => remembered[name] ?? address.get(name)));
    this.writeQuery(remembered);
    return true;
  }

  private writeQuery(queryParams: QueryValues): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams,
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }
}
