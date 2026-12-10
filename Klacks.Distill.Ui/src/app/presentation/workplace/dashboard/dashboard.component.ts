// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The dashboard ("Übersicht"), the start page after sign-in, made to be read at a glance: symbols, numbers and charts,
 * commands as round icon buttons with a tooltip. A hero row of tiles, each a link to its page: "Neue Notizen" (the number
 * since the mark, "100+" when it is only a lower bound, with "ansehen" and "als gesehen markieren"), "Fristen" (due today
 * or overdue, a red pill for the overdue), "Warteschlange" (waiting, a red pill for the given up), "KI heute" (a ring of
 * today's token use) and "Abruf" (a ring that turns and says "läuft" only while a pass runs, with since when beside it, and
 * otherwise stands still and says "bereit", with the time of the next pass and the outcome of the last beside it); the icon "Jetzt
 * abrufen" in the page head starts a pass. Below: a bar chart of the notes written in the last 14 days (every state, done ones too;
 * its link opens the tab "All"), the importance of the new
 * notes as a stacked bar with the most important ones, and the accounts as large icons with a count of their new notes and
 * a status dot. Each of the most important notes carries the small shared open command (NoteOpenButtonComponent), which keeps its
 * room in the row when the note has no open action. Each tile shows its own loading, error and retry; state, polling and requests
 * live in the page service.
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnInit } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FontAwesomeModule } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { NoteWritingReadinessService } from '../../../application/ai-settings/note-writing-readiness.service';
import { aiRingOf, runRingOf } from '../../../application/dashboard/dashboard-rings.helper';
import { runLineOf } from '../../../application/dashboard/run-line.helper';
import { DashboardPageService } from '../../../application/dashboard/dashboard-page.service';
import { accountDotOf, passDotOf } from '../../../application/shared/status-dot.helper';
import { StatusDot } from '../../../application/shared/status-dot.type';
import { mailboxState } from '../../../application/mailboxes/mailbox-state.helper';
import { LanguageService } from '../../../application/preferences/language.service';
import { OUTCOME_KEYS } from '../../../application/run/run-text-keys.constants';
import { accountName, listedAccountName } from '../../../domain/helpers/account-name.helper';
import { isChatMessage } from '../../../domain/helpers/chat-message.helper';
import { noteSourceKind } from '../../../domain/helpers/note-source-kind.helper';
import { formatDayMonth, formatTimeOfDate, parseTimestamp } from '../../../domain/helpers/date-format.helper';
import { importanceClassOf } from '../../../domain/helpers/importance-class.helper';
import { localDayKey } from '../../../domain/helpers/local-day.helper';
import { formatCount } from '../../../domain/helpers/number-format.helper';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { PipelineLastPass } from '../../../domain/models/pipeline/pipeline-last-pass.interface';
import { SETTINGS_ACCOUNTS_FRAGMENT } from '../../../domain/constants/app-paths.constants';
import { AccountIconComponent } from '../../icons/account-icon/account-icon.component';
import { NoteOpenButtonComponent } from '../../shared/note-open-button/note-open-button.component';
import { NoteWritingHintComponent } from '../../shared/note-writing-hint/note-writing-hint.component';
import { ShortTimestampPipe } from '../../shared/pipes/short-timestamp.pipe';
import { ShownAccountNamePipe } from '../../shared/pipes/shown-account-name.pipe';
import { RingGaugeComponent } from '../../shared/ring-gauge/ring-gauge.component';
import { StatusDotComponent } from '../../shared/status-dot/status-dot.component';
import { DASHBOARD_ICON_SIZES, DASHBOARD_ICONS } from './dashboard-icons.constants';
import { DASHBOARD_LINKS, DEADLINE_NOTES_QUERY, NEW_NOTES_QUERY, WRITTEN_NOTES_QUERY } from './dashboard-links.constants';
import { ACCOUNT_LABEL_KEY, ACCOUNT_LABEL_NEW_KEY, IMPORTANCE_LEVELS, UNKNOWN_OUTCOME_KEY } from './dashboard-text-keys.constants';
import { DayBarChartComponent } from './day-bar-chart/day-bar-chart.component';
import { TileErrorComponent } from './tile-error/tile-error.component';

const DOT_CLASS_PREFIX = 'dot dot-';

@Component({
  selector: 'app-dashboard',
  imports: [
    TranslateModule,
    RouterLink,
    FontAwesomeModule,
    StatusDotComponent,
    AccountIconComponent,
    NoteWritingHintComponent,
    NoteOpenButtonComponent,
    ShortTimestampPipe,
    ShownAccountNamePipe,
    RingGaugeComponent,
    DayBarChartComponent,
    TileErrorComponent,
  ],
  providers: [DashboardPageService, NoteWritingReadinessService],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DashboardComponent implements OnInit {
  protected readonly page = inject(DashboardPageService);
  protected readonly readiness = inject(NoteWritingReadinessService);
  private readonly router = inject(Router);
  protected readonly language = inject(LanguageService).language;

  protected readonly links = DASHBOARD_LINKS;
  protected readonly accountsFragment = SETTINGS_ACCOUNTS_FRAGMENT;
  protected readonly newNotesQuery = NEW_NOTES_QUERY;
  protected readonly deadlineQuery = DEADLINE_NOTES_QUERY;
  protected readonly writtenNotesQuery = WRITTEN_NOTES_QUERY;
  protected readonly icons = DASHBOARD_ICONS;
  protected readonly iconSizes = DASHBOARD_ICON_SIZES;
  protected readonly importanceLevels = IMPORTANCE_LEVELS;

  protected readonly markUtc = computed(() => new Date(this.page.seenMark().sinceMs).toISOString());
  protected readonly lastPass = computed<PipelineLastPass | null>(() => this.page.status()?.lastPass ?? null);
  protected readonly todayKey = computed(() => localDayKey(this.page.now()));
  protected readonly runDisabled = computed(() => this.page.starting() || this.page.status()?.running === true);
  protected readonly aiRing = computed(() => {
    const settings = this.page.settings.value();
    return settings === null ? null : aiRingOf(settings);
  });
  protected readonly runRing = computed(() => {
    const status = this.page.status();
    return status === null ? null : runRingOf(status, this.page.nextPass(), this.page.now());
  });
  protected readonly runLine = computed(() => {
    const status = this.page.status();
    return status === null ? null : runLineOf(status, this.page.nextPass(), this.language());
  });
  protected readonly passRunning = computed(() => this.page.status()?.running === true);
  protected readonly chartPartial = computed(() => this.page.dailyCounts()?.some((day) => day.count === null) ?? false);
  protected readonly importanceTotal = computed(() => {
    const importance = this.page.importance();
    return importance === null ? 0 : importance.high + importance.mid + importance.low;
  });

  ngOnInit(): void {
    this.page.load();
  }

  protected openNewNotes(): void {
    this.page.markSeen();
    void this.router.navigate([DASHBOARD_LINKS.notes], { queryParams: NEW_NOTES_QUERY });
  }

  protected outcomeKey(pass: PipelineLastPass): string {
    return Object.hasOwn(OUTCOME_KEYS, pass.outcome) ? OUTCOME_KEYS[pass.outcome] : UNKNOWN_OUTCOME_KEY;
  }

  protected passDotClass(pass: PipelineLastPass): string {
    return this.dotClass(passDotOf(pass));
  }

  protected accountDot(account: SourceAccountSummary): StatusDot {
    return accountDotOf(account);
  }

  protected count(value: number): string {
    return formatCount(value, this.language());
  }

  protected stateKey(account: SourceAccountSummary): string {
    return mailboxState(account).key;
  }

  protected newCountOf(account: SourceAccountSummary): number {
    return this.page.newPerAccount().get(account.id) ?? 0;
  }

  protected accountLabelKey(account: SourceAccountSummary): string {
    return this.newCountOf(account) > 0 ? ACCOUNT_LABEL_NEW_KEY : ACCOUNT_LABEL_KEY;
  }

  protected nameOf(account: SourceAccountSummary): string | null {
    return accountName(account);
  }

  protected noteAccountName(note: NoteListItem): string | null {
    return listedAccountName(this.page.accounts.value(), note.sourceAccountId, note.sourceAccountName, this.isChat(note));
  }

  protected noteIconKey(note: NoteListItem): string | null {
    return this.accountOf(note)?.iconKey ?? null;
  }

  protected instanceHostOf(note: NoteListItem): string | null {
    return this.accountOf(note)?.host ?? null;
  }

  protected noteKind(note: NoteListItem): SourceKind {
    return this.accountOf(note)?.kind ?? noteSourceKind(note.platform, note.chatContext);
  }

  protected importanceClass(importance: number): string {
    return importanceClassOf(importance);
  }

  protected noteTime(note: NoteListItem): string {
    const received = parseTimestamp(note.receivedUtc);
    if (received === null) return '';
    const day = localDayKey(received.getTime());
    return day === this.todayKey() ? formatTimeOfDate(received, this.language()) : formatDayMonth(day, this.language());
  }

  private dotClass(dot: StatusDot): string {
    return `${DOT_CLASS_PREFIX}${dot}`;
  }

  private accountOf(note: NoteListItem): SourceAccountSummary | undefined {
    return this.page.accounts.value().find((account) => account.id === note.sourceAccountId);
  }

  private isChat(note: NoteListItem): boolean {
    return isChatMessage(note.platform, note.chatContext);
  }
}
