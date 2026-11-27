// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page "Abruf": starts a pass in the background, says in plain words whether a pass is running, what the last pass did
 * (each counter that is not zero with one sentence, zeros folded away) and, per account (mailbox or chat account), its name,
 * its kind, the last sync and the last error; a warning is not shown as a failed attempt. An account is named by the rule of
 * accountName, so a raw Slack team id is never shown.
 * The status text is a live region; real errors are in an alert region. The state and the polling live in the page
 * service, which ends with the page. The page reads the AI settings once and says in one line, with a link, when the
 * default model cannot write notes.
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnInit } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { NoteWritingReadinessService } from '../../../application/ai-settings/note-writing-readiness.service';
import { MailboxRow } from '../../../application/mailboxes/mailbox-row.interface';
import { lastAttemptFailed, mailboxState } from '../../../application/mailboxes/mailbox-state.helper';
import { LanguageService } from '../../../application/preferences/language.service';
import { RunPageService } from '../../../application/run/run-page.service';
import { COUNTER_EXPLAIN_KEYS, COUNTER_KEYS, NO_RESULT_KEY, OUTCOME_KEYS, RESULT_KEYS } from '../../../application/run/run-text-keys.constants';
import { SLACK_KIND } from '../../../domain/constants/source-kinds.constants';
import { accountName } from '../../../domain/helpers/account-name.helper';
import { groupCounters } from '../../../domain/helpers/counter-groups.helper';
import { durationSeconds, formatDuration } from '../../../domain/helpers/duration-format.helper';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { SourceAuthKind } from '../../../domain/models/mailboxes/source-auth-kind.type';
import { CounterGroups } from '../../../domain/models/pipeline/counter-groups.interface';
import { PipelineLastPass } from '../../../domain/models/pipeline/pipeline-last-pass.interface';
import { NoteWritingHintComponent } from '../../shared/note-writing-hint/note-writing-hint.component';
import { TimeOfDayPipe } from '../../shared/pipes/time-of-day.pipe';
import { TimestampPipe } from '../../shared/pipes/timestamp.pipe';
import { RefreshButtonComponent } from '../../shared/refresh-button/refresh-button.component';

const SLACK_UNNAMED_KEY = 'mailboxes.slack-unnamed';
const SLACK_KIND_KEY = 'mailboxes.kind.slack';
const MICROSOFT_SIGN_IN_KEY = 'mailboxes.sign-in.microsoft';
const PASSWORD_SIGN_IN_KEY = 'mailboxes.sign-in.password';
const MICROSOFT_AUTH_KIND: SourceAuthKind = 'MicrosoftOAuth';

@Component({
  selector: 'app-run',
  imports: [TranslateModule, RefreshButtonComponent, TimestampPipe, TimeOfDayPipe, NoteWritingHintComponent],
  providers: [RunPageService, NoteWritingReadinessService],
  templateUrl: './run.component.html',
  styleUrl: './run.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RunComponent implements OnInit {
  protected readonly run = inject(RunPageService);
  private readonly readiness = inject(NoteWritingReadinessService);
  protected readonly language = inject(LanguageService).language;

  protected readonly outcomeKeys = OUTCOME_KEYS;
  protected readonly resultKeys = RESULT_KEYS;
  protected readonly counterKeys = COUNTER_KEYS;
  protected readonly explainKeys = COUNTER_EXPLAIN_KEYS;
  protected readonly noResultKey = NO_RESULT_KEY;
  protected readonly unnamedKey = SLACK_UNNAMED_KEY;

  protected readonly lastPass = computed<PipelineLastPass | null>(() => this.run.status()?.lastPass ?? null);

  protected readonly counterGroups = computed<CounterGroups | null>(() => {
    const counters = this.lastPass()?.counters;
    return counters ? groupCounters(counters) : null;
  });

  protected readonly durationText = computed<string | null>(() => {
    const pass = this.lastPass();
    const seconds = pass ? durationSeconds(pass.startedUtc, pass.finishedUtc) : null;
    return seconds === null || seconds < 1 ? null : formatDuration(seconds, this.language());
  });

  protected readonly durationUnreadable = computed(() => {
    const pass = this.lastPass();
    return pass !== null && durationSeconds(pass.startedUtc, pass.finishedUtc) === null;
  });

  protected readonly mailboxRows = computed<readonly MailboxRow[]>(() =>
    this.run.accounts.value().map((account) => ({ account, state: mailboxState(account), lastAttemptFailed: lastAttemptFailed(account) })),
  );

  ngOnInit(): void {
    this.run.load();
    this.readiness.check();
  }

  protected nameOf(account: SourceAccountSummary): string | null {
    return accountName(account);
  }

  protected kindKey(account: SourceAccountSummary): string {
    if (account.kind === SLACK_KIND) return SLACK_KIND_KEY;
    return account.authKind === MICROSOFT_AUTH_KIND ? MICROSOFT_SIGN_IN_KEY : PASSWORD_SIGN_IN_KEY;
  }
}
