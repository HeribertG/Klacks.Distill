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
 * raw value). A kind this UI does not know is shown like a summary. It offers "open in Slack/Telegram" in a new tab only for an address that passes the check of its platform
 * (safeTelegramOpenUrl for a Telegram note, which accepts only the supergroup message link https://t.me/c/<digits>/<digits>;
 * safeSlackOpenUrl for every other note), bound as the check returns it. Its label names the platform. An account name that is only a raw Slack team id is never shown (see accountName). Every text of a
 * note is shown as plain text, never as HTML. A past deadline says "overdue" and today's says "today" in words, compared
 * with the browser's local calendar day (CLOCK). State and requests live in the page service, which ends with the page.
 * A page change brings the top of the page into view, so the new page starts at its first note. When the list is empty
 * and nothing is filtered, the page reads the AI settings once and says in one line, with a link, when the default model
 * cannot write notes. The filters live in the filter menu, which the page shows in the top bar (HeaderSlotService) while
 * it is open. Filters and order live in the query parameters of the address (see noteFilterFromQuery), next to the search
 * term "q" of the header search: the page asks with what the address holds and asks again on page 1 when it changes; a
 * change in the menu only writes the address, replacing the history entry. "Reset filters" removes every filter and "q",
 * and keeps the order. Each card starts with a header band: the account with its icon (the default of the kind while the
 * account list is not there) and the received time in short form (the full time as tooltip and for screen readers) with
 * the open link, below them importance, kind, "without AI" and the deadline. The "App" badge stands next to the sender.
 */
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  OnInit,
  TemplateRef,
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { NoteWritingReadinessService } from '../../../application/ai-settings/note-writing-readiness.service';
import { NotesPageService } from '../../../application/notes/notes-page.service';
import { CLOCK } from '../../../application/polling/clock.token';
import { LanguageService } from '../../../application/preferences/language.service';
import { SLACK_PLATFORM, TELEGRAM_PLATFORM } from '../../../domain/constants/chat-platforms.constants';
import { MAIL_KIND, SLACK_KIND } from '../../../domain/constants/source-kinds.constants';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { listedAccountName } from '../../../domain/helpers/account-name.helper';
import { isChatMessage } from '../../../domain/helpers/chat-message.helper';
import { importanceClassOf } from '../../../domain/helpers/importance-class.helper';
import { deadlineState } from '../../../domain/helpers/deadline-state.helper';
import { hasActiveNoteFilter, NOTE_FILTER_RESET_QUERY, noteFilterFromQuery, noteFilterQuery, QueryValues } from '../../../domain/helpers/note-filter-query.helper';
import { notifyPreviewLabelKey } from '../../../domain/helpers/notify-preview.helper';
import { safeSlackOpenUrl } from '../../../domain/helpers/slack-open-url.helper';
import { safeTelegramOpenUrl } from '../../../domain/helpers/telegram-open-url.helper';
import { DeadlineState } from '../../../domain/models/notes/deadline-state.type';
import { NoteFilterChange } from '../../../domain/models/notes/note-filter-selection.type';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { AccountIconComponent } from '../../icons/account-icon/account-icon.component';
import { IconOpenExternalComponent } from '../../icons/icon-open-external.component';
import { ChatOriginComponent } from '../../shared/chat-origin/chat-origin.component';
import { NoteWritingHintComponent } from '../../shared/note-writing-hint/note-writing-hint.component';
import { CalendarDatePipe } from '../../shared/pipes/calendar-date.pipe';
import { ShownAccountNamePipe } from '../../shared/pipes/shown-account-name.pipe';
import { ShortTimestampPipe } from '../../shared/pipes/short-timestamp.pipe';
import { TimestampPipe } from '../../shared/pipes/timestamp.pipe';
import { SimplePaginationComponent } from '../../shared/simple-pagination/simple-pagination.component';
import { HeaderSlotService } from '../../surface/header/header-slot.service';
import { DEADLINE_KEYS } from './deadline-keys.constants';
import { FALLBACK_GIST_DISPLAY, GIST_DISPLAYS, OTHER_CONTENT_LABEL_KEY } from './gist-display.constants';
import { GistDisplay } from './gist-display.type';
import { NotesFilterMenuComponent } from './notes-filter-menu/notes-filter-menu.component';
import { NOTE_KIND_KEYS, UNKNOWN_NOTE_KIND_KEY } from './note-kind-keys.constants';

const OPEN_IN_SLACK_LABEL_KEY = 'notes.open-original-label';
const OPEN_IN_TELEGRAM_LABEL_KEY = 'notes.open-original-label-telegram';
const NOTE_ACCOUNT_ICON_SIZE = 32;
const OPEN_IN_SLACK_TEXT_KEY = 'notes.open-in-slack';
const OPEN_IN_TELEGRAM_TEXT_KEY = 'notes.open-in-telegram';

@Component({
  selector: 'app-notes',
  imports: [
    TranslateModule,
    SimplePaginationComponent,
    TimestampPipe,
    ShortTimestampPipe,
    CalendarDatePipe,
    NoteWritingHintComponent,
    ChatOriginComponent,
    ShownAccountNamePipe,
    NotesFilterMenuComponent,
    AccountIconComponent,
    IconOpenExternalComponent,
  ],
  providers: [NotesPageService, NoteWritingReadinessService],
  templateUrl: './notes.component.html',
  styleUrl: './notes.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotesComponent implements OnInit {
  protected readonly notes = inject(NotesPageService);
  private readonly readiness = inject(NoteWritingReadinessService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly headerSlot = inject(HeaderSlotService);
  private readonly notesPage = viewChild.required<ElementRef<HTMLElement>>('notesPage');
  private readonly filterMenu = viewChild.required<TemplateRef<unknown>>('filterMenu');
  protected readonly language = inject(LanguageService).language;

  private readonly clock = inject(CLOCK);
  protected readonly now = this.clock();
  protected readonly accountIconSize = NOTE_ACCOUNT_ICON_SIZE;
  protected readonly deadlineKeys = DEADLINE_KEYS;

  protected readonly filtersActive = computed(() => hasActiveNoteFilter(this.notes.filter()));

  constructor() {
    effect(() => {
      const emptyWithoutFilter = this.notes.result()?.totalCount === 0 && !this.filtersActive() && !this.notes.loading();
      if (emptyWithoutFilter) untracked(() => this.readiness.check());
    });
    let shownMenu: TemplateRef<unknown> | null = null;
    effect(() => {
      const template = this.filterMenu();
      shownMenu = template;
      untracked(() => this.headerSlot.show(template));
    });
    this.destroyRef.onDestroy(() => {
      if (shownMenu) this.headerSlot.clear(shownMenu);
    });
  }

  ngOnInit(): void {
    this.notes.loadAccounts();
    this.route.queryParamMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((params) => this.notes.select(noteFilterFromQuery((name) => params.get(name))));
  }

  protected deadlineState(deadline: string): DeadlineState {
    return deadlineState(deadline, this.clock());
  }

  protected isChat(note: NoteListItem): boolean {
    return isChatMessage(note.platform, note.chatContext);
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

  protected openLink(note: NoteListItem): string | null {
    if (note.platform === SLACK_PLATFORM) return safeSlackOpenUrl(note.openUrl);
    if (note.platform === TELEGRAM_PLATFORM) return safeTelegramOpenUrl(note.openUrl);
    return null;
  }

  protected openLabelKey(note: NoteListItem): string {
    return note.platform === TELEGRAM_PLATFORM ? OPEN_IN_TELEGRAM_LABEL_KEY : OPEN_IN_SLACK_LABEL_KEY;
  }

  protected openTextKey(note: NoteListItem): string {
    return note.platform === TELEGRAM_PLATFORM ? OPEN_IN_TELEGRAM_TEXT_KEY : OPEN_IN_SLACK_TEXT_KEY;
  }

  protected noteAccountName(note: NoteListItem): string | null {
    return listedAccountName(this.notes.accounts(), note.sourceAccountId, note.sourceAccountName, this.isChat(note));
  }

  protected noteIconKey(note: NoteListItem): string | null {
    return this.notes.accounts().find((account) => account.id === note.sourceAccountId)?.iconKey ?? null;
  }

  protected noteKind(note: NoteListItem): SourceKind {
    return this.notes.accounts().find((account) => account.id === note.sourceAccountId)?.kind ?? (this.isChat(note) ? SLACK_KIND : MAIL_KIND);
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

  private writeQuery(queryParams: QueryValues): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams,
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }
}
