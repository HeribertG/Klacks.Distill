// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { DEFAULT_NOTE_FILTER } from '../../../../application/notes/notes-page.service';
import { SourceAccountSummary } from '../../../../domain/models/mailboxes/source-account-summary.interface';
import { NoteFilterChange } from '../../../../domain/models/notes/note-filter-selection.type';
import { NoteListFilter } from '../../../../domain/models/notes/note-list-filter.interface';
import { RECEIVED_OLDER_THAN_DAYS } from '../../../../domain/constants/note-state.constants';
import { BundledTranslateLoader } from '../../../../testing/bundled-translate-loader.testing';
import { OLDER_THAN_KEYS } from '../note-state-keys.constants';
import { NotesFilterMenuComponent } from './notes-filter-menu.component';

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

describe('NotesFilterMenuComponent', () => {
  let fixture: ComponentFixture<NotesFilterMenuComponent>;
  let host: HTMLElement;

  const create = async (filter: Partial<NoteListFilter>, accounts: readonly SourceAccountSummary[] = [ACCOUNT], language = 'en'): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [NotesFilterMenuComponent],
      providers: [importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } }))],
    });
    TestBed.inject(TranslateService).use(language);
    fixture = TestBed.createComponent(NotesFilterMenuComponent);
    fixture.componentRef.setInput('filter', { ...DEFAULT_NOTE_FILTER, ...filter });
    fixture.componentRef.setInput('accounts', accounts);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
  };

  const summary = (): string => (host.querySelector('.filter-menu-summary')?.textContent ?? '').replace(/\s+/g, ' ').trim();

  it('names the account of a filter by its name, and by "Account" while it is not in the list', async () => {
    await create({ accountId: 'a-1' });
    expect(summary()).toBe('Privat');

    fixture.componentRef.setInput('accounts', []);
    fixture.detectChanges();
    expect(summary()).toBe('Account');
  });

  it('names a Slack workspace without a usable name by the placeholder, never by its raw team id', async () => {
    const unnamed: SourceAccountSummary = { ...ACCOUNT, id: 's-1', displayName: '', host: '', userName: 'T0123ABCD', kind: 'Slack', authKind: 'SlackUserToken' };
    await create({ accountId: 's-1' }, [unnamed]);

    expect(summary()).not.toContain('T0123ABCD');
    expect(host.textContent).not.toContain('T0123ABCD');
  });

  it('speaks German in the menu', async () => {
    await create({ minImportance: 2, hasDeadline: true }, [ACCOUNT], 'de');

    expect(summary()).toBe('Wichtigkeit ab 2 · mit Frist');
  });

  it('says "All notes" in German when nothing is chosen', async () => {
    await create({}, [ACCOUNT], 'de');

    expect(summary()).toBe('Alle Notizen');
  });

  it('emits only the field that changed', async () => {
    await create({});
    const changes: NoteFilterChange[] = [];
    fixture.componentInstance.changed.subscribe((change) => changes.push(change));

    const select = host.querySelector('#notes-filter-sort') as HTMLSelectElement;
    select.value = 'Received';
    select.dispatchEvent(new Event('change'));

    expect(changes).toEqual([{ sort: 'Received' }]);
  });

  it('offers the ages, emits the chosen one and none for "all"', async () => {
    await create({});
    const changes: NoteFilterChange[] = [];
    fixture.componentInstance.changed.subscribe((change) => changes.push(change));
    const select = host.querySelector('#notes-filter-older') as HTMLSelectElement;

    expect(Array.from(select.options).slice(1).map((option) => option.textContent?.trim())).toEqual([
      'more than 1 day ago',
      'more than 7 days ago',
      'more than 30 days ago',
    ]);
    select.value = '7';
    select.dispatchEvent(new Event('change'));
    select.value = '';
    select.dispatchEvent(new Event('change'));

    expect(changes).toEqual([{ olderThanDays: 7 }, { olderThanDays: null }]);
  });

  it('names the age in the summary', async () => {
    await create({ olderThanDays: 30 });

    expect(summary()).toBe('more than 30 days ago');
  });

  it('selects the age of the filter', async () => {
    await create({ olderThanDays: 7 });

    expect((host.querySelector('#notes-filter-older') as HTMLSelectElement).value).toBe('7');
  });

  it.each([...RECEIVED_OLDER_THAN_DAYS])('has a text for %s days', (days) => {
    expect(Object.hasOwn(OLDER_THAN_KEYS, days)).toBe(true);
  });
});
