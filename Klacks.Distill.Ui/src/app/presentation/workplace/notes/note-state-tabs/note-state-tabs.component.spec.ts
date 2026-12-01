// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoteStateCounts } from '../../../../domain/models/notes/note-state-counts.interface';
import { NoteStateFilter } from '../../../../domain/models/notes/note-state-filter.type';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { NoteStateTabsComponent } from './note-state-tabs.component';

const LISTED = '2026-11-28T09:00:00.000Z';
const COUNTS: NoteStateCounts = {
  open: 12,
  steppedBack: 4,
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
      expect(tabs().map(text)).toEqual(['(12)', '(4)', '(3)', '']);
      expect(tabs().map((tab) => tab.getAttribute('aria-label'))).toEqual(['Open, 12', 'Stepped back, 4', 'Done, 3', 'All']);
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

      expect(tabs().map(text)).toEqual(['', '', '']);
      expect(tabs().map((tab) => tab.getAttribute('aria-label'))).toEqual(['Open', 'Done', 'All']);
      expect(tabs()[1].getAttribute('aria-selected')).toBe('true');
    });

    it('emits the tab that is clicked', async () => {
      await create('Open', null);

      tabs()[1].click();
      tabs()[2].click();

      expect(chosen).toEqual(['Done', 'All']);
    });
  });

  describe('the tab "Stepped back" while it is empty', () => {
    const names = (): (string | null)[] => tabs().map((tab) => tab.getAttribute('aria-label'));
    const EMPTY: NoteStateCounts = { ...COUNTS, steppedBack: 0 };

    it('is not there at 0, so three tabs show: Open, Done, All', async () => {
      await create('Open', EMPTY);

      expect(names()).toEqual(['Open, 12', 'Done, 3', 'All']);
      expect(host.querySelector('app-icon-arrow-back')).toBeNull();
    });

    it('is not there while the counts are not loaded (no flash)', async () => {
      await create('Open', null);

      expect(names()).toEqual(['Open', 'Done', 'All']);
    });

    it('appears as soon as it has notes', async () => {
      await create('Open', EMPTY);
      fixture.componentRef.setInput('counts', { ...EMPTY, steppedBack: 2 });
      fixture.detectChanges();

      expect(names()).toEqual(['Open, 12', 'Stepped back, 2', 'Done, 3', 'All']);
    });

    it('stays while it is the chosen tab, also at 0, so nobody stands on a tab that is not there', async () => {
      await create('SteppedBack', EMPTY);

      expect(names()).toEqual(['Open, 12', 'Stepped back, 0', 'Done, 3', 'All']);
      expect(tabs()[1].getAttribute('aria-selected')).toBe('true');
      expect(tabs()[1].getAttribute('tabindex')).toBe('0');
    });

    it('stays while it is chosen even before the counts are loaded', async () => {
      await create('SteppedBack', null);

      expect(names()).toEqual(['Open', 'Stepped back', 'Done', 'All']);
    });

    it('goes when another tab is chosen and it is still empty', async () => {
      await create('SteppedBack', EMPTY);
      fixture.componentRef.setInput('state', 'Open');
      fixture.detectChanges();

      expect(names()).toEqual(['Open, 12', 'Done, 3', 'All']);
    });

    it.each([
      ['ArrowRight', 'Open', 'Done'],
      ['ArrowRight', 'All', 'Open'],
      ['ArrowLeft', 'Open', 'All'],
      ['ArrowLeft', 'Done', 'Open'],
      ['Home', 'All', 'Open'],
      ['End', 'Open', 'All'],
    ])('skips it: %s on "%s" chooses "%s" over the tabs that are shown', async (key, from, to) => {
      await create(from as NoteStateFilter, EMPTY);
      const start = tabs().findIndex((tab) => tab.getAttribute('aria-selected') === 'true');
      tabs()[start].focus();

      press(start, key);

      expect(chosen).toEqual([to]);
      expect(tabs().indexOf(document.activeElement as HTMLButtonElement)).toBe(names().findIndex((name) => name?.startsWith(to)));
    });

    it('keeps the ids and the panel link of the tabs that are shown', async () => {
      await create('Open', EMPTY);

      expect(tabs().map((tab) => tab.id)).toEqual(['note-state-tab-Open', 'note-state-tab-Done', 'note-state-tab-All']);
      expect(new Set(tabs().map((tab) => tab.getAttribute('aria-controls'))).size).toBe(1);
    });
  });

  describe('icons instead of text', () => {
    it('shows one icon per tab, the same one for the same state, never the double check of the mark-all command', async () => {
      await create('Open', COUNTS);

      expect(tabs().map((tab) => tab.querySelector('svg') !== null)).toEqual([true, true, true, true]);
      expect(tabs().map((tab) => tab.querySelector('app-icon-inbox, app-icon-arrow-back, app-icon-check-circle, app-icon-list')?.tagName.toLowerCase())).toEqual([
        'app-icon-inbox',
        'app-icon-arrow-back',
        'app-icon-check-circle',
        'app-icon-list',
      ]);
      expect(host.querySelector('app-icon-double-check')).toBeNull();
      expect(tabs().every((tab) => tab.querySelector('svg')?.getAttribute('aria-hidden') === 'true')).toBe(true);
    });

    it('shows no word in a tab, only the icon and the count as a number, and hides the count from the accessible name (it is in the label)', async () => {
      await create('Done', COUNTS);

      for (const tab of tabs()) {
        expect(text(tab)).toMatch(/^(\(\d+\))?$/);
        expect(tab.querySelector('.tab-count')?.getAttribute('aria-hidden') ?? 'true').toBe('true');
      }
      expect(tabs()[3].querySelector('.tab-count')).toBeNull();
    });

    it('names a tab with its name and count, in the language of the page', async () => {
      await create('Open', { ...COUNTS, open: 82 });

      expect(tabs()[0].getAttribute('aria-label')).toBe('Open, 82');
    });

    it.each([
      [0, 'Open'],
      [1, 'Stepped back'],
      [2, 'Done'],
      [3, 'All'],
    ])('shows the name of tab %i as a tooltip on hover and on keyboard focus', async (index, name) => {
      await create('Open', COUNTS);

      tabs()[index].dispatchEvent(new Event('mouseenter'));
      fixture.detectChanges();
      expect(document.querySelector('ngb-tooltip-window')?.textContent?.trim()).toBe(name);
      tabs()[index].dispatchEvent(new Event('mouseleave'));
      fixture.detectChanges();

      tabs()[index].dispatchEvent(new Event('focusin'));
      fixture.detectChanges();
      expect(document.querySelector('ngb-tooltip-window')?.textContent?.trim()).toBe(name);
      tabs()[index].dispatchEvent(new Event('focusout'));
      fixture.detectChanges();
    });

    it('keeps the tab row in one line with tabs of at least 44px, and the roving tabindex and the roles as before', async () => {
      await create('Done', COUNTS);

      const rules = Array.from(document.querySelectorAll('style'))
        .map((sheet) => sheet.textContent ?? '')
        .join(' ')
        .split('}')
        .filter((rule) => rule.includes('.nav-link') || rule.includes('.nav-tabs'))
        .join('}');
      expect(rules).toMatch(/flex-wrap:\s*nowrap/);
      expect(rules).toMatch(/min-width:\s*44px/);
      expect(rules).toMatch(/min-height:\s*44px/);
      expect(rules).toMatch(/white-space:\s*nowrap/);
      expect(tabs().map((tab) => tab.getAttribute('tabindex'))).toEqual(['-1', '-1', '0', '-1']);
      expect(tabs().every((tab) => tab.getAttribute('role') === 'tab')).toBe(true);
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
