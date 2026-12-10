// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoteAction } from '../../../../domain/models/notes/note-action.type';
import { NoteListItem } from '../../../../domain/models/notes/note-list-item.interface';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { NoteStateActionsComponent } from './note-state-actions.component';

const note = (overrides: Partial<NoteListItem> = {}): NoteListItem => ({
  messageRefId: 'ref-1',
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Anna',
  senderAddress: 'anna@example.org',
  subject: 'Betreff',
  receivedUtc: '2026-11-26T08:30:00Z',
  topic: 'Offerte',
  gist: 'Kurz',
  expectedAction: null,
  deadline: null,
  importance: 3,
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

describe('NoteStateActionsComponent', () => {
  let fixture: ComponentFixture<NoteStateActionsComponent>;
  let host: HTMLElement;

  const create = async (value: NoteListItem, busy = false): Promise<void> => {
    TestBed.configureTestingModule({ imports: [NoteStateActionsComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(NoteStateActionsComponent);
    fixture.componentRef.setInput('note', value);
    fixture.componentRef.setInput('busy', busy);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
  };

  const buttons = (): HTMLButtonElement[] => Array.from(host.querySelectorAll('button'));
  const attribute = (name: string): (string | null)[] => buttons().map((button) => button.getAttribute(name));

  it.each<[Partial<NoteListItem>, NoteAction[], string[], string[]]>([
    [{}, ['keep-open', 'done'], ['Keep "Offerte" open', 'Mark "Offerte" as done'], ['Keep open (P key). The note is still deleted 90 days after it was written.', 'Done (E or Del key)']],
    [
      { keptOpenUtc: '2026-11-28T09:00:00Z', stateReason: 'KeptOpenByYou' },
      ['release', 'done'],
      ['Stop keeping "Offerte" open', 'Mark "Offerte" as done'],
      ['Stop keeping open (P key)', 'Done (E or Del key)'],
    ],
    [{ state: 'SteppedBack' }, ['keep-open', 'done'], ['Keep "Offerte" open', 'Mark "Offerte" as done'], ['Keep open (P key). The note is still deleted 90 days after it was written.', 'Done (E or Del key)']],
    [{ state: 'Done', stateReason: 'DoneByYou' }, ['reopen'], ['Reopen "Offerte"'], ['Reopen (R key)']],
  ])('offers for %o the icon commands %o, each named with the topic and with a tooltip', async (overrides, actions, labels, titles) => {
    await create(note(overrides));

    expect(attribute('data-action')).toEqual(actions);
    expect(attribute('aria-label')).toEqual(labels);
    expect(attribute('title')).toEqual(titles);
    expect(buttons().every((button) => button.type === 'button' && (button.textContent ?? '').trim() === '')).toBe(true);
    expect(buttons().every((button) => button.querySelector('svg[aria-hidden="true"]') !== null)).toBe(true);
  });

  it('draws the pin filled only while the note is kept open, and the check filled only on a done note', async () => {
    await create(note({ keptOpenUtc: '2026-11-28T09:00:00Z' }));
    expect(attribute('class').map((value) => value?.includes('filled') ?? false)).toEqual([true, false]);

    TestBed.resetTestingModule();
    await create(note({ state: 'SteppedBack' }));
    expect(attribute('class').map((value) => value?.includes('filled') ?? false)).toEqual([false, false]);

    TestBed.resetTestingModule();
    await create(note({ state: 'Done', stateReason: 'DoneByYou' }));
    expect(attribute('class').map((value) => value?.includes('filled') ?? false)).toEqual([true]);
  });

  it('names the key of every command: P for the pin, E for done, R for reopen', async () => {
    await create(note({ keptOpenUtc: '2026-11-28T09:00:00Z' }));
    expect(attribute('aria-keyshortcuts')).toEqual(['P', 'E Delete']);

    TestBed.resetTestingModule();
    await create(note());
    expect(attribute('aria-keyshortcuts')).toEqual(['P', 'E Delete']);

    TestBed.resetTestingModule();
    await create(note({ state: 'Done', stateReason: 'DoneByYou' }));
    expect(attribute('aria-keyshortcuts')).toEqual(['R']);
  });

  it('emits the chosen action; while busy it is aria-disabled, ignores a click and keeps the focus', async () => {
    await create(note({ state: 'SteppedBack' }));
    const acted: NoteAction[] = [];
    fixture.componentInstance.acted.subscribe((action) => acted.push(action));

    buttons()[0].click();
    expect(acted).toEqual(['keep-open']);
    expect(attribute('aria-disabled')).toEqual([null, null]);

    buttons()[1].focus();
    fixture.componentRef.setInput('busy', true);
    fixture.detectChanges();
    buttons()[1].click();

    expect(attribute('aria-disabled')).toEqual(['true', 'true']);
    expect(buttons().some((button) => button.disabled)).toBe(false);
    expect(document.activeElement).toBe(buttons()[1]);
    expect(acted).toEqual(['keep-open']);
  });
});
