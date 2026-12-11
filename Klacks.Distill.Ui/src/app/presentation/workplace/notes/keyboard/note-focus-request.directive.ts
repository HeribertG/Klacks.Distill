// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Answers a request "bring this note card into view" (NoteFocusRequestService, for example from a point of the briefing) on the note
 * list: as soon as the list has finished loading, it scrolls the requested card to the middle and focuses it (the card focus then
 * makes it the active card), and clears the request. When the loaded list does not hold that note (it is on another page, or no longer
 * open, or the list is empty), a toast says so and the request is cleared; it sits on the tab panel, which stands whatever the list
 * shows, and clears a waiting request when the notes page goes away, so a request never fires later on another visit.
 * @param notes - The notes of the list as shown
 * @param loading - The list is not settled (a request is open, it failed or none came yet); the request waits
 */
import { afterNextRender, DestroyRef, Directive, effect, ElementRef, inject, Injector, input, untracked } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { NoteFocusRequestService } from '../../../../application/notes/note-focus-request.service';
import { NoteListItem } from '../../../../domain/models/notes/note-list-item.interface';
import { ToastService } from '../../../toast/toast.service';

const NOT_FOUND_KEY = 'notes.briefing.not-found';

@Directive({ selector: '[appNoteFocusRequest]' })
export class NoteFocusRequestDirective {
  readonly notes = input.required<readonly NoteListItem[]>({ alias: 'appNoteFocusRequest' });
  readonly loading = input(false);

  private readonly requests = inject(NoteFocusRequestService);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly injector = inject(Injector);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.requests.clear());
    effect(() => {
      const id = this.requests.pending();
      const notes = this.notes();
      if (id === null || this.loading()) return;
      untracked(() => {
        if (!notes.some((note) => note.messageRefId === id)) {
          this.requests.clear();
          this.toast.showError(this.translate.instant(NOT_FOUND_KEY));
          return;
        }
        afterNextRender(() => this.bringIntoView(id), { injector: this.injector });
      });
    });
  }

  private bringIntoView(id: string): void {
    if (this.requests.pending() !== id) return;
    this.requests.clear();
    const card = Array.from(this.element.nativeElement.querySelectorAll<HTMLElement>('[data-note-id]')).find(
      (candidate) => candidate.dataset['noteId'] === id,
    );
    if (card === undefined) return;
    if (typeof card.scrollIntoView === 'function') card.scrollIntoView({ block: 'center' });
    card.focus({ preventScroll: true });
  }
}
