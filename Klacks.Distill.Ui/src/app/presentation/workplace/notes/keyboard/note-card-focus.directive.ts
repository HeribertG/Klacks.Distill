// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Makes the list of note cards one stop of the Tab key and operable by keyboard. One card is the active one: the card that last
 * held the focus (a click on it, Tab, or the focus on one of its commands), else the first card. Only the active card is in the
 * Tab order (roving tabindex, see tabIndexOf). When the list is read again the active card stays the same note; when that note is
 * no longer in the list, the card that took its place (the next one, or the previous one at the end) becomes active and gets the
 * focus, but only when the focus was lost with the card (it would otherwise be taken from a field or a command elsewhere). A list
 * that shares no note with the one before (another page, another filter or tab) starts again at its first card without taking
 * the focus. An action of the page that moves its card away focuses the neighbour itself (NotesComponent.act, which also covers
 * the page title when the list empties); this directive covers the notes that leave when the list is read again, and finds the
 * focus already placed in that case.
 * The arrow keys move between the cards (left and right in reading order, up and down by visual row), Home and End to the first
 * and the last card, also from a command of a card. Enter on the card itself and the letters E, R and P on the card or one of its
 * commands are emitted as a command of that note; the page decides what they do. Enter on a command is left to the browser (its
 * own, trusted activation), but a held Enter there is held back, so keeping Enter pressed on a card never opens the note. Esc on a
 * command gives the focus back to its card. No key acts while the owner types in a field, with Ctrl, Alt or Meta, or while
 * composing.
 * @param notes - The notes of the cards in list order
 * @param cardCommand - Emits the key command and the note of its card
 */
import { afterNextRender, computed, Directive, DOCUMENT, effect, ElementRef, inject, Injector, input, linkedSignal, output, untracked } from '@angular/core';
import { NoteListItem } from '../../../../domain/models/notes/note-list-item.interface';
import { isTypingTarget } from '../typing-target.helper';
import { cardIndexAfter } from './card-grid-step.helper';
import { NoteCardCommand } from './note-card-command.interface';
import { NoteNavigation } from './note-navigation.type';
import { isBackToCardKey, isHeldActivation, noteCommandOf, noteNavigationOf } from './note-key-event.helper';
import { NOTE_OPEN_COMMAND } from './note-shortcut-keys.constants';

const NOTE_CARD_ID_ATTRIBUTE = 'data-note-id';
const CARD_SELECTOR = `[${NOTE_CARD_ID_ATTRIBUTE}]`;
const ACTIVE_TAB_INDEX = 0;
const INACTIVE_TAB_INDEX = -1;

const idOf = (note: NoteListItem): string => note.messageRefId;
const sharesNotes = (before: readonly NoteListItem[], after: readonly NoteListItem[]): boolean =>
  before.some((note) => after.some((other) => idOf(other) === idOf(note)));

@Directive({
  selector: '[appNoteCardFocus]',
  exportAs: 'noteCardFocus',
  host: { '(focusin)': 'onFocusIn($event)', '(keydown)': 'onKeydown($event)' },
})
export class NoteCardFocusDirective {
  readonly notes = input.required<readonly NoteListItem[]>({ alias: 'appNoteCardFocus' });
  readonly cardCommand = output<NoteCardCommand>();

  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly document = inject(DOCUMENT);
  private readonly injector = inject(Injector);
  private readonly chosenId = linkedSignal<readonly NoteListItem[], string | null>({
    source: this.notes,
    computation: (notes, previous) => {
      const id = previous?.value ?? null;
      if (id === null || notes.some((note) => idOf(note) === id)) return id;
      if (previous === undefined || !sharesNotes(previous.source, notes)) return null;
      const index = previous.source.findIndex((note) => idOf(note) === id);
      const taking = notes[Math.min(Math.max(index, 0), notes.length - 1)];
      return taking ? idOf(taking) : null;
    },
  });
  readonly activeId = computed(() => this.chosenId() ?? (this.notes()[0] ? idOf(this.notes()[0]) : null));
  private shownNotes: readonly NoteListItem[] = [];
  private shownId: string | null = null;

  constructor() {
    effect(() => {
      const notes = this.notes();
      const active = this.activeId();
      untracked(() => {
        const left = this.shownId !== null && !notes.some((note) => idOf(note) === this.shownId) && sharesNotes(this.shownNotes, notes);
        this.shownId = active;
        this.shownNotes = notes;
        if (left && active !== null) afterNextRender(() => this.focusWhenLost(active), { injector: this.injector });
      });
    });
  }

  tabIndexOf(note: NoteListItem): number {
    return idOf(note) === this.activeId() ? ACTIVE_TAB_INDEX : INACTIVE_TAB_INDEX;
  }

  protected onFocusIn(event: FocusEvent): void {
    const card = this.cardOf(event.target);
    const id = card?.getAttribute(NOTE_CARD_ID_ATTRIBUTE) ?? null;
    if (id !== null) this.chosenId.set(id);
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.defaultPrevented || isTypingTarget(event.target)) return;
    const card = this.cardOf(event.target);
    if (card === null) return;
    const backToCard = isBackToCardKey(event);
    if (event.target !== card && (backToCard || isHeldActivation(event))) {
      event.preventDefault();
      if (backToCard) card.focus();
      return;
    }
    const move = noteNavigationOf(event);
    if (move !== null) {
      event.preventDefault();
      this.move(card, move);
      return;
    }
    const command = noteCommandOf(event);
    if (command === null || (command === NOTE_OPEN_COMMAND && event.target !== card)) return;
    const note = this.notes().find((candidate) => idOf(candidate) === card.getAttribute(NOTE_CARD_ID_ATTRIBUTE));
    if (!note) return;
    event.preventDefault();
    this.cardCommand.emit({ note, command });
  }

  private move(card: HTMLElement, move: NoteNavigation): void {
    const cards = this.cards();
    const index = cards.indexOf(card);
    const target = cards[cardIndexAfter(cards.map((each) => each.getBoundingClientRect()), index, move)];
    target?.focus();
  }

  private focusWhenLost(id: string): void {
    const focused = this.document.activeElement;
    if (focused !== null && focused !== this.document.body) return;
    this.cards()
      .find((card) => card.getAttribute(NOTE_CARD_ID_ATTRIBUTE) === id)
      ?.focus();
  }

  private cards(): HTMLElement[] {
    return Array.from(this.element.nativeElement.querySelectorAll<HTMLElement>(CARD_SELECTOR));
  }

  private cardOf(target: EventTarget | null): HTMLElement | null {
    if (!(target instanceof Element)) return null;
    const card = target.closest<HTMLElement>(CARD_SELECTOR);
    return card !== null && this.element.nativeElement.contains(card) ? card : null;
  }
}
