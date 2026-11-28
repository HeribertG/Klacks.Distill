// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The dashboard ("Übersicht"), the start page after sign-in: six tiles, each headed by a link to its page. "Neu seit deinem
 * letzten Besuch" counts the notes received after the mark (or in the last 24 hours without one), how many of them are
 * important (4-5) and lists the five most important; "Neue Notizen ansehen" moves the mark to now and opens the notes newest
 * first, "Als gesehen markieren" only moves the mark. "Fristen" counts overdue and due-today deadlines, "Abruf" says
 * whether a pass runs, what the last one did and when the next is about due, "Konten" lists each account with its last read
 * and its state in plain words (never a raw error value), "Warteschlange" counts the waiting and the given-up messages and
 * "KI heute" shows today's token use of the budget and whether the default model can write notes. Each tile shows its own
 * loading, error and retry; state, polling and requests live in the page service, which ends with the page.
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnInit } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { NoteWritingReadinessService } from '../../../application/ai-settings/note-writing-readiness.service';
import { DashboardPageService } from '../../../application/dashboard/dashboard-page.service';
import { mailboxState } from '../../../application/mailboxes/mailbox-state.helper';
import { MailboxState } from '../../../application/mailboxes/mailbox-state.interface';
import { LanguageService } from '../../../application/preferences/language.service';
import { OUTCOME_KEYS } from '../../../application/run/run-text-keys.constants';
import { HIGH_IMPORTANCE_FROM } from '../../../domain/constants/importance.constants';
import { MAIL_KIND, SLACK_KIND } from '../../../domain/constants/source-kinds.constants';
import { accountName, listedAccountName } from '../../../domain/helpers/account-name.helper';
import { isChatMessage } from '../../../domain/helpers/chat-message.helper';
import { importanceClassOf } from '../../../domain/helpers/importance-class.helper';
import { formatCount } from '../../../domain/helpers/number-format.helper';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { PipelineCounters } from '../../../domain/models/pipeline/pipeline-counters.interface';
import { PipelineLastPass } from '../../../domain/models/pipeline/pipeline-last-pass.interface';
import { AccountIconComponent } from '../../icons/account-icon/account-icon.component';
import { NoteWritingHintComponent } from '../../shared/note-writing-hint/note-writing-hint.component';
import { ShortTimestampPipe } from '../../shared/pipes/short-timestamp.pipe';
import { ShownAccountNamePipe } from '../../shared/pipes/shown-account-name.pipe';
import { TimeOfDayPipe } from '../../shared/pipes/time-of-day.pipe';
import { DASHBOARD_LINKS, DEADLINE_NOTES_QUERY, NEW_NOTES_QUERY } from './dashboard-links.constants';
import { UNKNOWN_OUTCOME_KEY } from './dashboard-text-keys.constants';

@Component({
  selector: 'app-dashboard',
  imports: [TranslateModule, RouterLink, AccountIconComponent, NoteWritingHintComponent, ShortTimestampPipe, ShownAccountNamePipe, TimeOfDayPipe],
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
  protected readonly newNotesQuery = NEW_NOTES_QUERY;
  protected readonly deadlineQuery = DEADLINE_NOTES_QUERY;
  protected readonly highFrom = HIGH_IMPORTANCE_FROM;

  protected readonly markUtc = computed(() => new Date(this.page.seenMark().sinceMs).toISOString());
  protected readonly lastPass = computed<PipelineLastPass | null>(() => this.page.status()?.lastPass ?? null);
  protected readonly nextPassUtc = computed(() => {
    const next = this.page.nextPass();
    return next === null || next <= this.page.now() ? null : new Date(next).toISOString();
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

  protected notesMade(counters: PipelineCounters): number {
    return counters.distilled + counters.notified;
  }

  protected count(value: number): string {
    return formatCount(value, this.language());
  }

  protected stateOf(account: SourceAccountSummary): MailboxState {
    return mailboxState(account);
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

  protected noteKind(note: NoteListItem): SourceKind {
    return this.accountOf(note)?.kind ?? (this.isChat(note) ? SLACK_KIND : MAIL_KIND);
  }

  protected importanceClass(importance: number): string {
    return importanceClassOf(importance);
  }

  private accountOf(note: NoteListItem): SourceAccountSummary | undefined {
    return this.page.accounts.value().find((account) => account.id === note.sourceAccountId);
  }

  private isChat(note: NoteListItem): boolean {
    return isChatMessage(note.platform, note.chatContext);
  }
}
