// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one "open the original" command of a note, used wherever a single note is listed (note cards, dashboard rows). It shows an
 * icon-only control, or nothing, by what the API says about the note: a checked direct link becomes a link that opens in a new tab
 * without opener and referrer; a Microsoft mail (resolved on request) becomes a button that opens a blank tab inside the click,
 * asks the API for the address, checks it again and sends the tab there. While the request runs the button is disabled; a refusal
 * is shown as a toast with its own text; a browser that blocked the blank tab gets the checked address as the link itself, with a
 * toast that says to press the icon again. Without a link kind the note has no open action. In the compact form the component keeps
 * the room of the small icon even when it shows nothing, so the rows of a list do not shift.
 * @param note - The note the command belongs to
 * @param compact - True for a small icon in a dense row, false for the round primary button of a card
 * @param pending - True while the address is being asked for
 * @param readyUrl - The checked address when the browser blocked the blank tab; null otherwise
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { NoteOpenLinkResult } from '../../../application/notes/note-open-link-result.type';
import { NoteOpenLinkService } from '../../../application/notes/note-open-link.service';
import { directOpenLink, noteOpenAction } from '../../../domain/helpers/note-open-link.helper';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { OpenedTab } from '../../../domain/models/notes/opened-tab.interface';
import { IconOpenExternalComponent } from '../../icons/icon-open-external.component';
import { ToastService } from '../../toast/toast.service';
import { NOTE_OPEN_CARD_ICON_SIZE, NOTE_OPEN_COMPACT_ICON_SIZE, NOTE_OPEN_POPUP_BLOCKED_KEY } from './note-open-button.constants';
import { noteOpenKeys } from './note-open-keys.helper';
import { OPEN_TAB } from './open-tab.token';

@Component({
  selector: 'app-note-open-button',
  imports: [TranslateModule, IconOpenExternalComponent],
  templateUrl: './note-open-button.component.html',
  styleUrl: './note-open-button.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.note-open-compact]': 'compact()' },
})
export class NoteOpenButtonComponent {
  private readonly links = inject(NoteOpenLinkService);
  private readonly openTab = inject(OPEN_TAB);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private waitingTab: OpenedTab | null = null;

  readonly note = input.required<NoteListItem>();
  readonly compact = input(false);

  protected readonly pending = signal(false);
  protected readonly readyUrl = signal<string | null>(null);
  protected readonly action = computed(() => noteOpenAction(this.note()));
  protected readonly linkUrl = computed(() => this.readyUrl() ?? directOpenLink(this.note()));
  protected readonly keys = computed(() => noteOpenKeys(this.note()));
  protected readonly iconSize = computed(() => (this.compact() ? NOTE_OPEN_COMPACT_ICON_SIZE : NOTE_OPEN_CARD_ICON_SIZE));

  constructor() {
    this.destroyRef.onDestroy(() => this.waitingTab?.close());
  }

  protected openOnRequest(): void {
    if (this.pending()) return;
    this.waitingTab = this.openTab();
    this.pending.set(true);
    this.links
      .resolve(this.note().messageRefId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result) => this.finish(result));
  }

  private finish(result: NoteOpenLinkResult): void {
    const tab = this.waitingTab;
    this.waitingTab = null;
    this.pending.set(false);
    if (result.kind === 'failed') {
      tab?.close();
      if (result.messageKey !== null) this.toast.showError(this.translate.instant(result.messageKey));
      return;
    }
    if (tab === null) {
      this.readyUrl.set(result.url);
      this.toast.showSuccess(this.translate.instant(NOTE_OPEN_POPUP_BLOCKED_KEY));
      return;
    }
    tab.opener = null;
    tab.location.replace(result.url);
  }
}
