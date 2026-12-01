// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state tabs above the note list: Open, Stepped back and Done with their counts, and All without one, drawn like the tabs of
 * Klacks (standard-tabs.scss) as icons (inbox, bent arrow back, check in a circle, list), each with the count as a number
 * beside the icon. Where the row itself is wide enough (a container query on this component, not a window width) each tab shows
 * its name too, between icon and count; the name is always in the DOM and only the style shows it. The accessible name of a tab
 * is the same in both states ("Open, 82"; just the name where there is no count), so the visible name and count are hidden from
 * assistive technology. The name is a tooltip only while it is not shown as text; the tooltip also shows on keyboard focus. The
 * tab row never wraps. The tab "Stepped back" is shown only while it has notes (its count
 * is above 0) or is the chosen tab (so nobody stands on a tab that is not there); while the counts are not there it is hidden. The
 * arrow keys, Home and End work over the tabs that are shown. They are real tabs: a tablist with a name, four tabs with aria-selected, aria-controls on the
 * list panel of the page and a roving tabindex (the chosen tab is in the Tab order, the others are reached with the arrow keys).
 * Left and Right choose the neighbour tab (swapped in a right-to-left page, with wrap-around), Home and End the first and the
 * last; a key press chooses the tab and moves the focus to it. A click emits the tab; the page writes it into the address. Keys
 * with Ctrl, Alt, Meta or Shift are left alone. The counts are approximate (a separate read from the list).
 * @param state - The tab that is shown
 * @param counts - The counts of the tabs; null while they are not there (no numbers are shown then)
 * @param chosen - Emits the tab that is clicked or reached by a key
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  input,
  output,
  signal,
  viewChildren,
} from '@angular/core';
import { NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { NOTE_STATE_FILTERS } from '../../../../domain/constants/note-state.constants';
import { NoteStateCounts } from '../../../../domain/models/notes/note-state-counts.interface';
import { NoteStateFilter } from '../../../../domain/models/notes/note-state-filter.type';
import { IconArrowBackComponent } from '../../../icons/icon-arrow-back.component';
import { IconCheckCircleComponent } from '../../../icons/icon-check-circle.component';
import { IconInboxComponent } from '../../../icons/icon-inbox.component';
import { IconListComponent } from '../../../icons/icon-list.component';
import { NOTE_STATE_PANEL_ID, NOTE_STATE_TAB_KEYS, NOTE_STATE_TAB_NAMED_COUNT_KEY, noteStateTabId } from '../note-state-keys.constants';

const KEY_NEXT = 'ArrowRight';
const KEY_PREVIOUS = 'ArrowLeft';
const KEY_FIRST = 'Home';
const KEY_LAST = 'End';
const RTL = 'rtl';
const DIRECTION_ATTRIBUTE = '[dir]';
const STEP = 1;
const HIDDEN_WHILE_EMPTY: NoteStateFilter = 'SteppedBack';
const NAME_SELECTOR = '.tab-name';
const DISPLAY_NONE = 'none';

@Component({
  selector: 'app-note-state-tabs',
  imports: [TranslateModule, NgbTooltip, IconInboxComponent, IconArrowBackComponent, IconCheckCircleComponent, IconListComponent],
  templateUrl: './note-state-tabs.component.html',
  styleUrl: './note-state-tabs.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NoteStateTabsComponent {
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly tabs = viewChildren<ElementRef<HTMLButtonElement>>('tab');
  private readonly destroyRef = inject(DestroyRef);
  private readonly nameDisplayed = signal(false);

  readonly state = input.required<NoteStateFilter>();
  readonly counts = input.required<NoteStateCounts | null>();
  readonly chosen = output<NoteStateFilter>();

  protected readonly visibleStates = computed(() =>
    NOTE_STATE_FILTERS.filter((option) => option !== HIDDEN_WHILE_EMPTY || option === this.state() || (this.counts()?.steppedBack ?? 0) > 0),
  );
  protected readonly labelKeys = NOTE_STATE_TAB_KEYS;
  protected readonly panelId = NOTE_STATE_PANEL_ID;
  protected readonly namedCountKey = NOTE_STATE_TAB_NAMED_COUNT_KEY;
  protected readonly tabId = noteStateTabId;
  protected readonly nameShown = this.nameDisplayed.asReadonly();

  constructor() {
    afterNextRender(() => this.watchNameDisplay());
  }

  protected countOf(state: NoteStateFilter): number | null {
    const counts = this.counts();
    if (counts === null) return null;
    if (state === 'Open') return counts.open;
    if (state === 'SteppedBack') return counts.steppedBack;
    return state === 'Done' ? counts.done : null;
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.ctrlKey || event.altKey || event.metaKey || event.shiftKey || event.isComposing) return;
    const target = this.targetIndex(event.key, this.focusedIndex(event.target));
    if (target === null) return;
    event.preventDefault();
    const option = this.visibleStates()[target];
    if (option !== this.state()) this.chosen.emit(option);
    this.tabs()[target]?.nativeElement.focus();
  }

  private focusedIndex(eventTarget: EventTarget | null): number {
    const index = this.tabs().findIndex((tab) => tab.nativeElement === eventTarget);
    return index === -1 ? this.visibleStates().indexOf(this.state()) : index;
  }

  private targetIndex(key: string, current: number): number | null {
    const last = this.visibleStates().length - STEP;
    if (key === KEY_FIRST) return 0;
    if (key === KEY_LAST) return last;
    if (key !== KEY_NEXT && key !== KEY_PREVIOUS) return null;
    const forward = (key === KEY_NEXT) !== this.isRightToLeft();
    const next = current + (forward ? STEP : -STEP);
    if (next > last) return 0;
    return next < 0 ? last : next;
  }

  private watchNameDisplay(): void {
    if (typeof ResizeObserver === 'undefined') return;
    const host = this.element.nativeElement;
    const read = (): void => {
      const name = host.querySelector(NAME_SELECTOR);
      this.nameDisplayed.set(name !== null && globalThis.getComputedStyle(name).display !== DISPLAY_NONE);
    };
    const observer = new ResizeObserver(read);
    observer.observe(host);
    this.destroyRef.onDestroy(() => observer.disconnect());
    read();
  }

  private isRightToLeft(): boolean {
    const host = this.element.nativeElement;
    return globalThis.getComputedStyle(host).direction === RTL || host.closest(DIRECTION_ATTRIBUTE)?.getAttribute('dir') === RTL;
  }
}
