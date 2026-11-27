// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The notes page: the distilled notes as cards (importance with a text, kind, sender, gist, what is expected, deadline,
 * the reason for the rating) with filters for importance, kind, account and deadline, an order and paging. A chat note
 * names who wrote ("someone" when the name is empty, never the raw user id) and the kind of conversation with its label
 * ("a conversation" when it is empty), is marked "without AI" when a fixed rule made it, and shows its gist by the kind
 * the API gives (gistKind): a summary as it is, the start of the other person's message as a labelled quotation in the
 * quotation marks of the language, Distill's own sentence as a labelled notice without quotation marks, and a label value
 * of a message without text as its translated label (one of the eight known values, otherwise the label "other", never the
 * raw value). A kind this UI does not know is shown like a summary. It offers "open the original" in a new tab only for an address that passes safeSlackOpenUrl, bound as the
 * check returns it. An account name that is only a raw Slack team id is never shown (see accountName). Every text of a
 * note is shown as plain text, never as HTML. A past deadline says "overdue" and today's says "today" in words, compared
 * with the browser's local calendar day (CLOCK). State and requests live in the page service, which ends with the page.
 * A page change brings the top of the page into view, so the new page starts at its first note. When the list is empty
 * and nothing is filtered, the page reads the AI settings once and says in one line, with a link, when the default model
 * cannot write notes. The search term comes from the query parameter "q" of the address (written by the header search):
 * the page opens with it and asks again on page 1 when it changes; "reset filters" also removes it from the address.
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, inject, OnInit, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { map, skip } from 'rxjs';
import { NoteWritingReadinessService } from '../../../application/ai-settings/note-writing-readiness.service';
import { DEFAULT_NOTE_FILTER, NotesPageService } from '../../../application/notes/notes-page.service';
import { CLOCK } from '../../../application/polling/clock.token';
import { SEARCH_QUERY_PARAMETER } from '../../../domain/constants/search.constants';
import { accountName, listedAccountName } from '../../../domain/helpers/account-name.helper';
import { isChatMessage } from '../../../domain/helpers/chat-message.helper';
import { deadlineState } from '../../../domain/helpers/deadline-state.helper';
import { notifyPreviewLabelKey } from '../../../domain/helpers/notify-preview.helper';
import { safeSlackOpenUrl } from '../../../domain/helpers/slack-open-url.helper';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { DeadlineState } from '../../../domain/models/notes/deadline-state.type';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { LanguageService } from '../../../application/preferences/language.service';
import { ChatOriginComponent } from '../../shared/chat-origin/chat-origin.component';
import { NoteWritingHintComponent } from '../../shared/note-writing-hint/note-writing-hint.component';
import { CalendarDatePipe } from '../../shared/pipes/calendar-date.pipe';
import { ShownAccountNamePipe } from '../../shared/pipes/shown-account-name.pipe';
import { TimestampPipe } from '../../shared/pipes/timestamp.pipe';
import { SimplePaginationComponent } from '../../shared/simple-pagination/simple-pagination.component';
import { DEADLINE_KEYS } from './deadline-keys.constants';
import { FALLBACK_GIST_DISPLAY, GIST_DISPLAYS, OTHER_CONTENT_LABEL_KEY } from './gist-display.constants';
import { GistDisplay } from './gist-display.type';
import { NOTE_KIND_KEYS, UNKNOWN_NOTE_KIND_KEY } from './note-kind-keys.constants';
import {
  ANY_OPTION_VALUE,
  DEADLINE_NO_VALUE,
  DEADLINE_YES_VALUE,
  HIGH_IMPORTANCE_FROM,
  IMPORTANCE_CLASS_HIGH,
  IMPORTANCE_CLASS_LOW,
  IMPORTANCE_CLASS_MID,
  IMPORTANCE_OPTIONS,
  MID_IMPORTANCE_FROM,
  NOTE_KINDS,
  NOTE_SORT_KEYS,
  NOTE_SORTS,
} from './notes-filter-options.constants';


@Component({
  selector: 'app-notes',
  imports: [
    TranslateModule,
    SimplePaginationComponent,
    TimestampPipe,
    CalendarDatePipe,
    NoteWritingHintComponent,
    ChatOriginComponent,
    ShownAccountNamePipe,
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
  private readonly notesPage = viewChild.required<ElementRef<HTMLElement>>('notesPage');
  protected readonly language = inject(LanguageService).language;

  protected readonly importanceOptions = IMPORTANCE_OPTIONS;
  protected readonly kindOptions = NOTE_KINDS;
  protected readonly sortOptions = NOTE_SORTS;
  private readonly clock = inject(CLOCK);
  protected readonly kindKeys = NOTE_KIND_KEYS;
  protected readonly deadlineKeys = DEADLINE_KEYS;
  protected readonly sortKeys = NOTE_SORT_KEYS;
  protected readonly anyValue = ANY_OPTION_VALUE;
  protected readonly deadlineYesValue = DEADLINE_YES_VALUE;
  protected readonly deadlineNoValue = DEADLINE_NO_VALUE;

  protected readonly filtersActive = computed(() => {
    const filter = this.notes.filter();
    return (
      filter.minImportance !== null || filter.kind !== null || filter.accountId !== null || filter.hasDeadline !== null || !!filter.search
    );
  });

  constructor() {
    effect(() => {
      const emptyWithoutFilter = this.notes.result()?.totalCount === 0 && !this.filtersActive() && !this.notes.loading();
      if (emptyWithoutFilter) untracked(() => this.readiness.check());
    });
  }

  ngOnInit(): void {
    this.notes.load(this.route.snapshot.queryParamMap.get(SEARCH_QUERY_PARAMETER) ?? '');
    this.route.queryParamMap
      .pipe(
        map((params) => params.get(SEARCH_QUERY_PARAMETER) ?? ''),
        skip(1),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((term) => this.notes.changeSearch(term));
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
    return safeSlackOpenUrl(note.openUrl);
  }

  protected accountOptionName(account: SourceAccountSummary): string | null {
    return accountName(account);
  }

  protected noteAccountName(note: NoteListItem): string | null {
    return listedAccountName(this.notes.accounts(), note.sourceAccountId, note.sourceAccountName, this.isChat(note));
  }

  protected importanceClass(importance: number): string {
    if (importance >= HIGH_IMPORTANCE_FROM) return IMPORTANCE_CLASS_HIGH;
    return importance >= MID_IMPORTANCE_FROM ? IMPORTANCE_CLASS_MID : IMPORTANCE_CLASS_LOW;
  }

  protected chooseImportance(value: string): void {
    this.notes.changeFilter({ minImportance: IMPORTANCE_OPTIONS.find((option) => String(option) === value) ?? null });
  }

  protected chooseKind(value: string): void {
    this.notes.changeFilter({ kind: NOTE_KINDS.find((kind) => kind === value) ?? null });
  }

  protected chooseMailbox(value: string): void {
    this.notes.changeFilter({ accountId: this.notes.accounts().find((account) => account.id === value)?.id ?? null });
  }

  protected chooseDeadline(value: string): void {
    this.notes.changeFilter({ hasDeadline: value === DEADLINE_YES_VALUE ? true : value === DEADLINE_NO_VALUE ? false : null });
  }

  protected chooseSort(value: string): void {
    this.notes.changeFilter({ sort: NOTE_SORTS.find((sort) => sort === value) ?? DEFAULT_NOTE_FILTER.sort });
  }

  protected changePage(page: number): void {
    this.notes.changePage(page);
    const top = this.notesPage().nativeElement;
    if (typeof top.scrollIntoView === 'function') top.scrollIntoView({ block: 'start' });
  }

  protected resetFilters(): void {
    this.notes.resetFilters();
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { [SEARCH_QUERY_PARAMETER]: null },
      queryParamsHandling: 'merge',
    });
  }
}
