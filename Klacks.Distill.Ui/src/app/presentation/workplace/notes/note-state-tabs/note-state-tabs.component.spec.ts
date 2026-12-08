// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NoteStateCounts } from '../../../../domain/models/notes/note-state-counts.interface';
import { NoteStateTab } from '../../../../domain/models/notes/note-state-tab.type';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { NoteStateTabsComponent } from './note-state-tabs.component';

const LISTED = '2026-11-28T09:00:00.000Z';
const COUNTS: NoteStateCounts = {
  open: 12,
  steppedBack: 4,
  done: 7,
  listedAtUtc: LISTED,
  openDigest: 'd41d8cd98f00b204e9800998ecf8427e',
  steppedBackDigest: 'd41d8cd98f00b204e9800998ecf8427e',
};
const STATES: readonly NoteStateTab[] = ['Open', 'Done', 'All'];

describe('NoteStateTabsComponent', () => {
  let fixture: ComponentFixture<NoteStateTabsComponent>;
  let host: HTMLElement;
  let chosen: NoteStateTab[];

  const create = async (state: NoteStateTab, counts: NoteStateCounts | null): Promise<void> => {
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
  const countText = (tab: Element): string => text(tab.querySelector('.tab-count') ?? document.createElement('i'));
  const nameText = (tab: Element): string => text(tab.querySelector('.tab-name') ?? document.createElement('i'));
  const press = (index: number, key: string, init: KeyboardEventInit = {}): KeyboardEvent => {
    const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init });
    tabs()[index].dispatchEvent(event);
    return event;
  };

  afterEach(() => document.body.removeAttribute('dir'));

  describe('the tabs', () => {
    it('is a named tablist with three tabs, counts for two of them, and the chosen one selected', async () => {
      await create('Open', COUNTS);

      const list = host.querySelector('[role="tablist"]');
      expect(list?.getAttribute('aria-label')).toBe('Notes by state');
      expect(host.querySelector('[role="group"]')).toBeNull();
      expect(tabs().map(countText)).toEqual(['(12)', '(7)', '']);
      expect(tabs().map((tab) => tab.getAttribute('aria-label'))).toEqual(['Open, 12', 'Done, 7', 'All']);
      expect(tabs().map((tab) => tab.getAttribute('aria-selected'))).toEqual(['true', 'false', 'false']);
      expect(tabs().every((tab) => tab.type === 'button' && !tab.hasAttribute('aria-pressed'))).toBe(true);
      expect(tabs().map((tab) => tab.classList.contains('active'))).toEqual([true, false, false]);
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

      expect(tabs().map((tab) => tab.getAttribute('tabindex'))).toEqual(['-1', '0', '-1']);
    });

    it('shows no numbers while the counts are not there', async () => {
      await create('Done', null);

      expect(tabs().map(countText)).toEqual(['', '', '']);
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

  describe('the tab "Done" and the filter "read or moved"', () => {
    it('counts the done tab with the notes Distill took out of Open itself, and only those while "read or moved" applies', async () => {
      await create('Done', COUNTS);
      expect(tabs()[1].getAttribute('aria-label')).toBe('Done, 7');

      fixture.componentRef.setInput('readOrMoved', true);
      fixture.detectChanges();
      expect(tabs()[1].getAttribute('aria-label')).toBe('Done, 4');
      expect(tabs()[0].getAttribute('aria-label')).toBe('Open, 12');
    });

    it('has no tab "Stepped back" and no bent arrow, also when such notes exist', async () => {
      await create('Open', COUNTS);

      expect(tabs().map(nameText)).toEqual(['Open', 'Done', 'All']);
      expect(host.querySelector('app-icon-arrow-back')).toBeNull();
    });
  });

  describe('icons instead of text', () => {
    it('shows one icon per tab, the same one for the same state, never the double check of the mark-all command', async () => {
      await create('Open', COUNTS);

      expect(tabs().map((tab) => tab.querySelector('svg') !== null)).toEqual([true, true, true]);
      expect(tabs().map((tab) => tab.querySelector('app-icon-inbox, app-icon-check-circle, app-icon-list')?.tagName.toLowerCase())).toEqual([
        'app-icon-inbox',
        'app-icon-check-circle',
        'app-icon-list',
      ]);
      expect(host.querySelector('app-icon-double-check')).toBeNull();
      expect(tabs().every((tab) => tab.querySelector('svg')?.getAttribute('aria-hidden') === 'true')).toBe(true);
    });

    it('has icon, name and count in this order in every tab, the name and the count hidden from assistive technology', async () => {
      await create('Done', COUNTS);

      expect(tabs().map(nameText)).toEqual(['Open', 'Done', 'All']);
      for (const tab of tabs()) {
        const parts = Array.from(tab.children).map((child) => (child.tagName.toLowerCase().startsWith('app-icon') ? 'icon' : child.className));
        expect(parts[0]).toBe('icon');
        expect(parts[1]).toBe('tab-name');
        expect(tab.querySelector('.tab-name')?.getAttribute('aria-hidden')).toBe('true');
        expect(tab.querySelector('.tab-count')?.getAttribute('aria-hidden') ?? 'true').toBe('true');
      }
      expect(tabs()[2].querySelector('.tab-count')).toBeNull();
    });

    it('names a tab with its name and count, in the language of the page', async () => {
      await create('Open', { ...COUNTS, open: 82 });

      expect(tabs()[0].getAttribute('aria-label')).toBe('Open, 82');
    });

    it.each([
      [0, 'Open'],
      [1, 'Done'],
      [2, 'All'],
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
      expect(tabs().map((tab) => tab.getAttribute('tabindex'))).toEqual(['-1', '0', '-1']);
      expect(tabs().every((tab) => tab.getAttribute('role') === 'tab')).toBe(true);
    });
  });

  describe('the name beside the icon where the row is wide enough', () => {
    const MEASURED_ROW_WIDTHS = { de: 482.1, en: 449.1, fr: 486.3, it: 483.2 };
    const SLACK_LIMIT = 80;
    const styleText = (): string =>
      Array.from(document.querySelectorAll('style'))
        .map((sheet) => sheet.textContent ?? '')
        .join(' ');
    const threshold = (): number => Number(styleText().match(/@container\s*\(min-width:\s*(\d+(?:\.\d+)?)px\)/)?.[1] ?? Number.NaN);

    it('is switched by the width of the row itself, with a threshold that covers the widest measured row and leaves a margin', async () => {
      await create('Open', COUNTS);

      const widest = Math.max(...Object.values(MEASURED_ROW_WIDTHS));
      expect(styleText()).toMatch(/container-type:\s*inline-size/);
      expect(threshold()).toBeGreaterThanOrEqual(widest);
      expect(threshold()).toBeLessThanOrEqual(widest + SLACK_LIMIT);
    });

    it('hides the name by default and shows it only inside the container query', async () => {
      await create('Open', COUNTS);

      const css = styleText();
      const start = css.indexOf('@container');
      expect(start).toBeGreaterThan(-1);
      expect(css.slice(0, start)).toMatch(/\.tab-name[^{]*\{\s*display:\s*none/);
      expect(css.slice(0, start)).not.toMatch(/\.tab-name[^{]*\{\s*display:\s*inline/);
      expect(css.slice(start)).toMatch(/\.tab-name[^{]*\{\s*display:\s*inline/);
    });

    it('keeps the accessible name the same whether the name is shown or not, and carries it once', async () => {
      await create('Open', { ...COUNTS, open: 82 });

      expect(tabs()[0].getAttribute('aria-label')).toBe('Open, 82');
      expect(tabs()[0].querySelector('.tab-name')?.getAttribute('aria-hidden')).toBe('true');
      expect(tabs()[0].querySelector('.tab-count')?.getAttribute('aria-hidden')).toBe('true');
    });

    describe('the tooltip', () => {
      let handlers: (() => void)[];
      const showName = (shown: boolean): void => {
        host.querySelectorAll<HTMLElement>('.tab-name').forEach((name) => name.style.setProperty('display', shown ? 'inline' : 'none'));
        handlers.forEach((handler) => handler());
        fixture.detectChanges();
      };
      const hover = (index: number): string | undefined => {
        tabs()[index].dispatchEvent(new Event('mouseenter'));
        fixture.detectChanges();
        const shown = document.querySelector('ngb-tooltip-window')?.textContent?.trim();
        tabs()[index].dispatchEvent(new Event('mouseleave'));
        fixture.detectChanges();
        return shown;
      };

      beforeEach(() => {
        handlers = [];
        vi.stubGlobal(
          'ResizeObserver',
          class {
            constructor(handler: () => void) {
              handlers.push(handler);
            }
            observe(): void {}
            disconnect(): void {}
          },
        );
      });

      afterEach(() => vi.unstubAllGlobals());

      it('shows only while the name is not shown as text, and again when the row gets narrow', async () => {
        await create('Open', COUNTS);

        showName(false);
        expect(hover(1)).toBe('Done');

        showName(true);
        expect(hover(1)).toBeUndefined();

        showName(false);
        expect(hover(1)).toBe('Done');
      });
    });
  });

  describe('the keyboard', () => {
    it.each([
      ['ArrowRight', 'Open', 1],
      ['ArrowRight', 'Done', 2],
      ['ArrowLeft', 'Done', 0],
      ['ArrowRight', 'All', 0],
      ['ArrowLeft', 'Open', 2],
      ['Home', 'Done', 0],
      ['End', 'Open', 2],
    ])('%s on the tab "%s" chooses and focuses tab %i', async (key, from, to) => {
      await create(from as NoteStateTab, COUNTS);
      const start = STATES.indexOf(from as NoteStateTab);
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
      tabs()[1].focus();

      press(1, 'ArrowRight');
      expect(chosen).toEqual(['Open']);
      expect(document.activeElement).toBe(tabs()[0]);

      fixture.componentRef.setInput('state', 'Open');
      fixture.detectChanges();
      press(0, 'ArrowLeft');
      expect(chosen).toEqual(['Open', 'Done']);
    });

    it('takes the direction of the page, not of an earlier test', async () => {
      await create('Done', COUNTS);

      press(1, 'ArrowRight');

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
