// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoteStateCounts } from '../../../../domain/models/notes/note-state-counts.interface';
import { NoteStateFilter } from '../../../../domain/models/notes/note-state-filter.type';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { NoteStateTabsComponent } from './note-state-tabs.component';

const LISTED = '2026-11-28T09:00:00.000Z';

describe('NoteStateTabsComponent', () => {
  let fixture: ComponentFixture<NoteStateTabsComponent>;
  let host: HTMLElement;

  const create = async (state: NoteStateFilter, counts: NoteStateCounts | null): Promise<void> => {
    TestBed.configureTestingModule({ imports: [NoteStateTabsComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(NoteStateTabsComponent);
    fixture.componentRef.setInput('state', state);
    fixture.componentRef.setInput('counts', counts);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
  };

  const buttons = (): HTMLButtonElement[] => Array.from(host.querySelectorAll('button'));
  const text = (element: Element): string => (element.textContent ?? '').replace(/\s+/g, ' ').trim();

  it('shows the four tabs in a named group, with counts for three of them, and presses the chosen one', async () => {
    await create('Open', { open: 12, steppedBack: 0, done: 3, listedAtUtc: LISTED, openDigest: 'd41d8cd98f00b204e9800998ecf8427e', steppedBackDigest: 'd41d8cd98f00b204e9800998ecf8427e' });

    expect(host.querySelector('[role="group"]')?.getAttribute('aria-label')).toBe('Notes by state');
    expect(buttons().map(text)).toEqual(['Open (12)', 'Stepped back (0)', 'Done (3)', 'All']);
    expect(buttons().map((button) => button.getAttribute('aria-pressed'))).toEqual(['true', 'false', 'false', 'false']);
    expect(buttons().every((button) => button.type === 'button')).toBe(true);
  });

  it('shows no numbers while the counts are not there', async () => {
    await create('Done', null);

    expect(buttons().map(text)).toEqual(['Open', 'Stepped back', 'Done', 'All']);
    expect(buttons()[2].getAttribute('aria-pressed')).toBe('true');
  });

  it('emits the tab that is chosen', async () => {
    await create('Open', null);
    const chosen: NoteStateFilter[] = [];
    fixture.componentInstance.chosen.subscribe((state) => chosen.push(state));

    buttons()[2].click();
    buttons()[3].click();

    expect(chosen).toEqual(['Done', 'All']);
  });
});
