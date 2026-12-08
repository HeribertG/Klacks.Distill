// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The filter menu of the notes page, shown in the top bar: a field that looks like a select, with the filter icon (a funnel) in
 * place of the select's arrow, and names the chosen filters (the first two, then "+N", all of them in its tooltip; "All notes"
 * when nothing is chosen; the order only when it is not the default), and below it a panel with the selects for importance, kind,
 * account, deadline, the age (received more than 1, 7 or 30 days ago), the switch "read or moved" (only the notes Distill took out
 * of Open itself; offered under the tabs Done and All, disabled under Open, where it has no effect and is not named) and the order,
 * and "reset filters" (the state tab is not a filter and stays). A change works at once; the panel stays open while a select changes and closes on a click outside or Escape.
 * Account names go through the shared account-name resolution, never a raw Slack team id.
 * @param filter - The filter of the list as it is now
 * @param accounts - The accounts offered by the account filter
 * @param changed - Emits the filter fields that were changed
 * @param resetRequested - Emits when "reset filters" is chosen
 */
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { NgbDropdown, NgbDropdownMenu, NgbDropdownToggle, NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { DEADLINE_NO_VALUE, DEADLINE_YES_VALUE, DEFAULT_NOTE_SORT, IMPORTANCE_OPTIONS, NOTE_KINDS, NOTE_SORTS } from '../../../../domain/constants/note-filter.constants';
import { NOTE_STATE_OPEN, RECEIVED_OLDER_THAN_DAYS } from '../../../../domain/constants/note-state.constants';
import { accountName } from '../../../../domain/helpers/account-name.helper';
import { hasActiveNoteFilter, readOrMovedApplies } from '../../../../domain/helpers/note-filter-query.helper';
import { SourceAccountSummary } from '../../../../domain/models/mailboxes/source-account-summary.interface';
import { NoteFilterChange, NoteFilterSelection } from '../../../../domain/models/notes/note-filter-selection.type';
import { IconFilterComponent } from '../../../icons/icon-filter.component';
import { ShownAccountNamePipe } from '../../../shared/pipes/shown-account-name.pipe';
import { NOTE_KIND_KEYS } from '../note-kind-keys.constants';
import { OLDER_THAN_KEYS } from '../note-state-keys.constants';
import { ANY_OPTION_VALUE, NOTE_SORT_KEYS, SUMMARY_SHOWN_PARTS } from '../notes-filter-options.constants';
import { SummaryPart } from './summary-part.type';

const IMPORTANCE_SUMMARY_KEY = 'notes.filter.summary-importance';
const UNKNOWN_ACCOUNT_KEY = 'notes.filter.mailbox';
const DEADLINE_YES_KEY = 'notes.filter.deadline-yes';
const DEADLINE_NO_KEY = 'notes.filter.deadline-no';
const READ_OR_MOVED_KEY = 'notes.filter.read-or-moved';
const FILTER_ICON_SIZE = 16;

@Component({
  selector: 'app-notes-filter-menu',
  imports: [TranslateModule, NgTemplateOutlet, NgbDropdown, NgbDropdownToggle, NgbDropdownMenu, NgbTooltip, ShownAccountNamePipe, IconFilterComponent],
  templateUrl: './notes-filter-menu.component.html',
  styleUrl: './notes-filter-menu.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotesFilterMenuComponent {
  readonly filter = input.required<NoteFilterSelection>();
  readonly accounts = input.required<readonly SourceAccountSummary[]>();
  readonly changed = output<NoteFilterChange>();
  readonly resetRequested = output<void>();

  protected readonly importanceOptions = IMPORTANCE_OPTIONS;
  protected readonly kindOptions = NOTE_KINDS;
  protected readonly sortOptions = NOTE_SORTS;
  protected readonly kindKeys = NOTE_KIND_KEYS;
  protected readonly sortKeys = NOTE_SORT_KEYS;
  protected readonly anyValue = ANY_OPTION_VALUE;
  protected readonly deadlineYesValue = DEADLINE_YES_VALUE;
  protected readonly deadlineNoValue = DEADLINE_NO_VALUE;
  protected readonly olderOptions = RECEIVED_OLDER_THAN_DAYS;
  protected readonly olderKeys = OLDER_THAN_KEYS;
  protected readonly filterIconSize = FILTER_ICON_SIZE;

  protected readonly parts = computed<readonly SummaryPart[]>(() => {
    const filter = this.filter();
    const parts: SummaryPart[] = [];
    if (filter.minImportance !== null) parts.push({ kind: 'text', key: IMPORTANCE_SUMMARY_KEY, params: { value: filter.minImportance } });
    if (filter.kind !== null) parts.push({ kind: 'text', key: NOTE_KIND_KEYS[filter.kind] });
    if (filter.accountId !== null) parts.push(this.accountPart(filter.accountId));
    if (filter.hasDeadline !== null) parts.push({ kind: 'text', key: filter.hasDeadline ? DEADLINE_YES_KEY : DEADLINE_NO_KEY });
    const older = RECEIVED_OLDER_THAN_DAYS.find((days) => days === filter.olderThanDays);
    if (older !== undefined) parts.push({ kind: 'text', key: OLDER_THAN_KEYS[older] });
    if (readOrMovedApplies(filter)) parts.push({ kind: 'text', key: READ_OR_MOVED_KEY });
    if (filter.sort !== DEFAULT_NOTE_SORT) parts.push({ kind: 'text', key: NOTE_SORT_KEYS[filter.sort] });
    return parts;
  });
  protected readonly shownParts = computed(() => this.parts().slice(0, SUMMARY_SHOWN_PARTS));
  protected readonly hiddenCount = computed(() => Math.max(0, this.parts().length - SUMMARY_SHOWN_PARTS));
  protected readonly filtersActive = computed(() => hasActiveNoteFilter(this.filter()));
  protected readonly readOrMovedOffered = computed(() => this.filter().state !== NOTE_STATE_OPEN);

  protected accountOptionName(account: SourceAccountSummary): string | null {
    return accountName(account);
  }

  protected chooseImportance(value: string): void {
    this.changed.emit({ minImportance: IMPORTANCE_OPTIONS.find((option) => String(option) === value) ?? null });
  }

  protected chooseKind(value: string): void {
    this.changed.emit({ kind: NOTE_KINDS.find((kind) => kind === value) ?? null });
  }

  protected chooseMailbox(value: string): void {
    this.changed.emit({ accountId: this.accounts().find((account) => account.id === value)?.id ?? null });
  }

  protected chooseDeadline(value: string): void {
    this.changed.emit({ hasDeadline: value === DEADLINE_YES_VALUE ? true : value === DEADLINE_NO_VALUE ? false : null });
  }

  protected chooseOlder(value: string): void {
    this.changed.emit({ olderThanDays: RECEIVED_OLDER_THAN_DAYS.find((days) => String(days) === value) ?? null });
  }

  protected chooseReadOrMoved(checked: boolean): void {
    this.changed.emit({ readOrMoved: checked });
  }

  protected chooseSort(value: string): void {
    this.changed.emit({ sort: NOTE_SORTS.find((sort) => sort === value) ?? DEFAULT_NOTE_SORT });
  }

  private accountPart(accountId: string): SummaryPart {
    const account = this.accounts().find((candidate) => candidate.id === accountId);
    return account ? { kind: 'account', name: accountName(account) } : { kind: 'text', key: UNKNOWN_ACCOUNT_KEY };
  }
}
