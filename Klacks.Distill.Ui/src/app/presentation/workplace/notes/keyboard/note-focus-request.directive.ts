// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Answers a request "bring this note card into view" (NoteFocusRequestService, for example from a point of the briefing) on the note
 * list: as soon as the list has finished loading, it scrolls the requested card to the middle, focuses it (the card focus then makes
 * it the active card), marks it as the card the owner jumped to (landedId, shown with a lasting outline that does not depend on the
 * focus) and clears the request. When the loaded list does not hold that note, it asks once for the page that holds it (locate; the
 * page reads the list again under the same filter) and waits for that list; only when that list does not hold it either (the note is
 * no longer open, or the list is empty) a toast says so and the request is cleared. The mark ends when another card gets the focus or
 * a new request comes. It sits on the tab panel, which stands whatever the list shows, and clears a waiting request when the notes
 * page goes away, so a request never fires later on another visit.
 * @param notes - The notes of the list as shown
 * @param loading - The list is not settled (a request is open, it failed or none came yet); the request waits
 * @param locate - Emits the message reference id of a requested note the shown list does not hold, once per request
 */
import { afterNextRender, DestroyRef, Directive, effect, ElementRef, inject, Injector, input, output, signal, untracked } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { NoteFocusRequestService } from '../../../../application/notes/note-focus-request.service';
import { NoteListItem } from '../../../../domain/models/notes/note-list-item.interface';
import { ToastService } from '../../../toast/toast.service';

const NOT_FOUND_KEY = 'notes.briefing.not-found';
const CARD_SELECTOR = '[data-note-id]';
const NOTE_ID_KEY = 'noteId';

@Directive({
  selector: '[appNoteFocusRequest]',
  exportAs: 'noteFocusRequest',
  host: { '(focusin)': 'onFocusIn($event)' },
})
export class NoteFocusRequestDirective {
  readonly notes = input.required<readonly NoteListItem[]>({ alias: 'appNoteFocusRequest' });
  readonly loading = input(false);
  readonly locate = output<string>();

  private readonly requests = inject(NoteFocusRequestService);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly injector = inject(Injector);
  private readonly landed = signal<string | null>(null);
  private located: string | null = null;

  readonly landedId = this.landed.asReadonly();

  constructor() {
    inject(DestroyRef).onDestroy(() => this.requests.clear());
    effect(() => {
      const id = this.requests.pending();
      const notes = this.notes();
      if (id === null || this.loading()) return;
      untracked(() => this.answer(id, notes));
    });
  }

  protected onFocusIn(event: FocusEvent): void {
    const card = event.target instanceof Element ? event.target.closest<HTMLElement>(CARD_SELECTOR) : null;
    if (card !== null && card.dataset[NOTE_ID_KEY] !== this.landed()) this.landed.set(null);
  }

  private answer(id: string, notes: readonly NoteListItem[]): void {
    this.landed.set(null);
    if (notes.some((note) => note.messageRefId === id)) {
      this.located = null;
      afterNextRender(() => this.bringIntoView(id), { injector: this.injector });
      return;
    }
    if (this.located !== id) {
      this.located = id;
      this.locate.emit(id);
      return;
    }
    this.located = null;
    this.requests.clear();
    this.toast.showError(this.translate.instant(NOT_FOUND_KEY));
  }

  private bringIntoView(id: string): void {
    if (this.requests.pending() !== id) return;
    this.requests.clear();
    const card = Array.from(this.element.nativeElement.querySelectorAll<HTMLElement>(CARD_SELECTOR)).find(
      (candidate) => candidate.dataset[NOTE_ID_KEY] === id,
    );
    if (card === undefined) return;
    if (typeof card.scrollIntoView === 'function') card.scrollIntoView({ block: 'center' });
    card.focus({ preventScroll: true });
    this.landed.set(id);
  }
}
