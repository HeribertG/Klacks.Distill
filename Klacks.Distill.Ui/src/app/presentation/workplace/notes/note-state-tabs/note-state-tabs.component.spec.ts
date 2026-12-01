// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoteStateCounts } from '../../../../domain/models/notes/note-state-counts.interface';
import { NoteStateFilter } from '../../../../domain/models/notes/note-state-filter.type';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { NoteStateTabsComponent } from './note-state-tabs.component';

const LISTED = '2026-11-28T09:00:00.000Z';
const COUNTS: NoteStateCounts = {
  open: 12,
  steppedBack: 0,
  done: 3,
  listedAtUtc: LISTED,
  openDigest: 'd41d8cd98f00b204e9800998ecf8427e',
  steppedBackDigest: 'd41d8cd98f00b204e9800998ecf8427e',
};
const STATES: readonly NoteStateFilter[] = ['Open', 'SteppedBack', 'Done', 'All'];

describe('NoteStateTabsComponent', () => {
  let fixture: ComponentFixture<NoteStateTabsComponent>;
  let host: HTMLElement;
  let chosen: NoteStateFilter[];

  const create = async (state: NoteStateFilter, counts: NoteStateCounts | null): Promise<void> => {
    TestBed.configureTestingModule({ imports: [NoteStateTabsComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(NoteStateTabsComponent);
    fixture.componentRef.setInput('state', state);
    fixture.componentRef.setInput('counts', counts);
    chosen = [];
    fixture.componentInstance.chosen.subscribe((value) => chosen.push(value));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
  };

  const tabs = (): HTMLButtonElement[] => Array.from(host.querySelectorAll('[role="tab"]'));
  const text = (element: Element): string => (element.textContent ?? '').replace(/\s+/g, ' ').trim();
  const press = (index: number, key: string, init: KeyboardEventInit = {}): KeyboardEvent => {
    const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init });
    tabs()[index].dispatchEvent(event);
    return event;
  };

  afterEach(() => document.body.removeAttribute('dir'));

  describe('the tabs', () => {
    it('is a named tablist with four tabs, counts for three of them, and the chosen one selected', async () => {
      await create('Open', COUNTS);

      const list = host.querySelector('[role="tablist"]');
      expect(list?.getAttribute('aria-label')).toBe('Notes by state');
      expect(host.querySelector('[role="group"]')).toBeNull();
      expect(tabs().map(text)).toEqual(['Open (12)', 'Stepped back (0)', 'Done (3)', 'All']);
      expect(tabs().map((tab) => tab.getAttribute('aria-selected'))).toEqual(['true', 'false', 'false', 'false']);
      expect(tabs().every((tab) => tab.type === 'button' && !tab.hasAttribute('aria-pressed'))).toBe(true);
      expect(tabs().map((tab) => tab.classList.contains('active'))).toEqual([true, false, false, false]);
    });

    it('uses the tab styles of Klacks: a tab bar with nav tabs whose items carry no role of their own', async () => {
      await create('Open', COUNTS);

      expect(host.querySelector('.standard-tabs-header > ul.nav.nav-tabs')).not.toBeNull();
      expect(tabs().every((tab) => tab.classList.contains('nav-link') && tab.parentElement?.classList.contains('nav-item'))).toBe(true);
      expect(Array.from(host.querySelectorAll('li')).every((item) => item.getAttribute('role') === 'presentation')).toBe(true);
    });

    it('gives every tab an id and points all of them at the panel of the page', async () => {
      await create('Done', COUNTS);

      expect(tabs().map((tab) => tab.id)).toEqual(STATES.map((state) => `note-state-tab-${state}`));
      expect(tabs().every((tab) => tab.getAttribute('aria-controls') === 'note-state-panel')).toBe(true);
    });

    it('keeps only the chosen tab in the Tab order (roving tabindex)', async () => {
      await create('Done', COUNTS);

      expect(tabs().map((tab) => tab.getAttribute('tabindex'))).toEqual(['-1', '-1', '0', '-1']);
    });

    it('shows no numbers while the counts are not there', async () => {
      await create('Done', null);

      expect(tabs().map(text)).toEqual(['Open', 'Stepped back', 'Done', 'All']);
      expect(tabs()[2].getAttribute('aria-selected')).toBe('true');
    });

    it('emits the tab that is clicked', async () => {
      await create('Open', null);

      tabs()[2].click();
      tabs()[3].click();

      expect(chosen).toEqual(['Done', 'All']);
    });
  });

  describe('the keyboard', () => {
    it.each([
      ['ArrowRight', 'Open', 1],
      ['ArrowRight', 'Done', 3],
      ['ArrowLeft', 'Done', 1],
      ['ArrowRight', 'All', 0],
      ['ArrowLeft', 'Open', 3],
      ['Home', 'Done', 0],
      ['End', 'Open', 3],
    ])('%s on the tab "%s" chooses and focuses tab %i', async (key, from, to) => {
      await create(from as NoteStateFilter, COUNTS);
      const start = STATES.indexOf(from as NoteStateFilter);
      tabs()[start].focus();

      const event = press(start, key);

      expect(chosen).toEqual([STATES[to]]);
      expect(document.activeElement).toBe(tabs()[to]);
      expect(event.defaultPrevented).toBe(true);
    });

    it('chooses nothing but keeps the focus when Home is pressed on the first tab', async () => {
      await create('Open', COUNTS);
      tabs()[0].focus();

      press(0, 'Home');

      expect(chosen).toEqual([]);
      expect(document.activeElement).toBe(tabs()[0]);
    });

    it('swaps the arrows in a right-to-left page', async () => {
      document.body.setAttribute('dir', 'rtl');
      await create('Done', COUNTS);
      tabs()[2].focus();

      press(2, 'ArrowRight');
      expect(chosen).toEqual(['SteppedBack']);
      expect(document.activeElement).toBe(tabs()[1]);

      fixture.componentRef.setInput('state', 'SteppedBack');
      fixture.detectChanges();
      press(1, 'ArrowLeft');
      expect(chosen).toEqual(['SteppedBack', 'Done']);
    });

    it('takes the direction of the page, not of an earlier test', async () => {
      await create('Done', COUNTS);

      press(2, 'ArrowRight');

      expect(chosen).toEqual(['All']);
    });

    it.each([
      ['ArrowDown', {}],
      ['a', {}],
      ['Enter', {}],
      ['ArrowRight', { ctrlKey: true }],
      ['ArrowRight', { altKey: true }],
      ['ArrowRight', { metaKey: true }],
      ['ArrowRight', { shiftKey: true }],
      ['e', {}],
      ['E', { shiftKey: true }],
    ])('leaves the key %s with %o alone', async (key, init) => {
      await create('Open', COUNTS);
      tabs()[0].focus();

      const event = press(0, key, init);

      expect(chosen).toEqual([]);
      expect(event.defaultPrevented).toBe(false);
      expect(document.activeElement).toBe(tabs()[0]);
    });
  });
});
