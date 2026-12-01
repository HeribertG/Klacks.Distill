// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one "open the original" command of a note, used wherever a single note is listed (note cards, dashboard rows). It shows an
 * icon-only control, or nothing, by what the API says about the note: a checked direct link becomes a link that opens in a new tab
 * without opener and referrer; a Microsoft mail (resolved on request) becomes a button that opens a blank tab inside the click,
 * asks the API for the address, checks it again and sends the tab there. The tab loses its opener at once, before anything is
 * asked. While the request runs the button is disabled; a refusal is shown as a toast with its own text; a browser that blocked the
 * blank tab, or a tab that cannot be sent to the address, gives the checked address as the link itself, with a toast that says to
 * press the icon again; an answer that comes after the owner closed the blank tab ends silently. The focus goes back to the control
 * when the answer is in, also when the button has turned into a link. A Telegram private chat has an app link (tg://user?id=), checked
 * by the helper and handed to the template as a trusted address only after that check, without a new tab: it starts the Telegram program,
 * nothing more. Without a link kind the note has no open action. In the compact form the component keeps
 * the room of the small icon even when it shows nothing, so the rows of a list do not shift.
 * @param note - The note the command belongs to
 * @param instanceHost - The instance host of the note's account, needed to check the link of a Mastodon note; null when it is not known
 * @param compact - True for a small icon in a dense row, false for the round primary button of a card
 * @param pending - True while the address is being asked for
 * @param readyUrl - The checked address when the browser blocked the blank tab; null otherwise
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DomSanitizer, SafeUrl } from '@angular/platform-browser';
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

const CONTROL_SELECTOR = '.open-original-link';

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
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly sanitizer = inject(DomSanitizer);
  private waitingTab: OpenedTab | null = null;

  readonly note = input.required<NoteListItem>();
  readonly compact = input(false);
  readonly instanceHost = input<string | null>(null);

  protected readonly pending = signal(false);
  protected readonly readyUrl = signal<string | null>(null);
  protected readonly action = computed(() => noteOpenAction(this.note(), this.instanceHost()));
  protected readonly linkUrl = computed(() => this.readyUrl() ?? directOpenLink(this.note(), this.instanceHost()));
  protected readonly isAppLink = computed(() => this.readyUrl() === null && this.note().openLinkKind === 'App' && this.linkUrl() !== null);
  protected readonly appHref = computed<SafeUrl | null>(() => {
    const url = this.linkUrl();
    return this.isAppLink() && url !== null ? this.sanitizer.bypassSecurityTrustUrl(url) : null;
  });
  protected readonly keys = computed(() => noteOpenKeys(this.note()));
  protected readonly iconSize = computed(() => (this.compact() ? NOTE_OPEN_COMPACT_ICON_SIZE : NOTE_OPEN_CARD_ICON_SIZE));

  constructor() {
    this.destroyRef.onDestroy(() => this.waitingTab?.close());
  }

  protected openOnRequest(): void {
    if (this.pending()) return;
    this.waitingTab = this.openTab();
    if (this.waitingTab !== null) this.waitingTab.opener = null;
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
    this.focusControlAfterRender();
    if (tab !== null && tab.closed) return;
    if (result.kind === 'failed') {
      tab?.close();
      if (result.messageKey !== null) this.toast.showError(this.translate.instant(result.messageKey, result.messageParams));
      return;
    }
    if (tab === null || !this.sendTab(tab, result.url)) {
      this.readyUrl.set(result.url);
      this.toast.showSuccess(this.translate.instant(NOTE_OPEN_POPUP_BLOCKED_KEY));
    }
  }

  private sendTab(tab: OpenedTab, url: string): boolean {
    try {
      tab.location.replace(url);
      return true;
    } catch {
      this.closeQuietly(tab);
      return false;
    }
  }

  private closeQuietly(tab: OpenedTab): void {
    try {
      tab.close();
    } catch {
      return;
    }
  }

  private focusControlAfterRender(): void {
    afterNextRender(() => this.element.nativeElement.querySelector<HTMLElement>(CONTROL_SELECTOR)?.focus(), { injector: this.injector });
  }
}
