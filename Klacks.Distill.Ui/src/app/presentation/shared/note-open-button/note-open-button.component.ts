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
 * the room of the small icon even when it shows nothing, so the rows of a list do not shift. A verified service mail whose entry page
 * passes the browser-side check opens its service there: that link becomes the primary control, and the mail control (direct link or
 * Outlook button, with its pending state, its fallback link and the focus) moves into a small envelope icon beside it. The direct
 * https link of a chat note with a vault service key, and the service link of a mail, carry that key in data-distill-vault-service for the browser
 * extension; the Telegram program link, the Outlook button, its fallback link and the envelope never do.
 * A Microsoft mail whose open links in Outlook are not set up, or need a new setup, shows the same icon with a small gear; its
 * tooltip names the account. A click opens the setup prompt of that mailbox (set up now, later, do not ask again). When the setup
 * succeeds, the closing click of the dialog opens this note's mail like the Outlook button (completing what the owner wanted) and
 * the control stays the Outlook button; "do not ask again" says so in a toast. Both tell the list through openLinksChanged, so it
 * can read the notes again (the other notes of the mailbox lose the gear, or open the inbox).
 * focusControl() moves the keyboard focus to the primary control (the key Enter on a note card uses it) and says whether it could;
 * it never clicks. The next Enter is then the browser's own activation of the focused link or button, a trusted click, so the
 * browser extension of the vault can hold back a vault link and sign in. A disabled control (a request is running) takes no focus.
 * Opening the original (the direct link of a mail or chat note, also the fallback link, the Outlook button, or the Telegram program
 * link) tells the NoteRecheckService that the note was opened, so its message is checked when the owner comes back (the service
 * decides which notes it remembers: mail, Telegram and Slack); the gear of the setup and the service link do not.
 * @param note - The note the command belongs to
 * @param instanceHost - The instance host of the note's account, needed to check the link of a Mastodon note; null when it is not known
 * @param compact - True for a small icon in a dense row, false for the round primary button of a card
 * @param pending - True while the address is being asked for
 * @param readyUrl - The checked address when the browser blocked the blank tab; null otherwise
 * @param setUpDone - True once the open links of the note's mailbox were set up from this control
 * @param openLinksChanged - Emits after the open links of the note's mailbox were set up or declined from this control
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  input,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DomSanitizer, SafeUrl } from '@angular/platform-browser';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faEnvelope, faGear } from '@fortawesome/free-solid-svg-icons';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { NoteOpenLinkResult } from '../../../application/notes/note-open-link-result.type';
import { NoteOpenLinkService } from '../../../application/notes/note-open-link.service';
import { NoteRecheckService } from '../../../application/notes/note-recheck.service';
import { VAULT_CHAT_SERVICE_KEYS } from '../../../domain/constants/vault.constants';
import { directOpenLink, noteOpenAction } from '../../../domain/helpers/note-open-link.helper';
import { serviceEntryLink } from '../../../domain/helpers/service-entry-link.helper';
import { vaultServiceKeyOf } from '../../../domain/helpers/vault-service-key.helper';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { OpenedTab } from '../../../domain/models/notes/opened-tab.interface';
import { IconOpenExternalComponent } from '../../icons/icon-open-external.component';
import { ToastService } from '../../toast/toast.service';
import { shownAccountName } from '../account-name/shown-account-name.helper';
import { DeviceCodeDialogRequest } from '../device-code-dialog/device-code-dialog-request.type';
import { DeviceCodeDialogResult } from '../device-code-dialog/device-code-dialog-result.interface';
import { DeviceCodeDialogComponent } from '../device-code-dialog/device-code-dialog.component';
import { LARGE_DIALOG } from '../dialog/dialog-sizes.constants';
import { openGuardedDialog } from '../dialog/open-guarded-dialog.helper';
import {
  NOTE_OPEN_CARD_ICON_SIZE,
  NOTE_OPEN_COMPACT_ICON_SIZE,
  NOTE_OPEN_LINKS_DECLINED_KEY,
  NOTE_OPEN_POPUP_BLOCKED_KEY,
  NOTE_OPEN_SET_UP_LABEL_KEY,
  NOTE_OPEN_SET_UP_TITLE_KEY,
  NOTE_OPEN_SET_UP_DIALOG_TITLE_ID,
} from './note-open-button.constants';
import { noteOpenKeys } from './note-open-keys.helper';
import { OPEN_TAB } from './open-tab.token';

const CONTROL_SELECTOR = '.open-original-link';
const ENVELOPE_SELECTOR = '.open-mail-link';

@Component({
  selector: 'app-note-open-button',
  imports: [TranslateModule, IconOpenExternalComponent, FaIconComponent],
  templateUrl: './note-open-button.component.html',
  styleUrl: './note-open-button.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.note-open-compact]': 'compact()', '[class.note-open-pair]': 'envelope()' },
})
export class NoteOpenButtonComponent {
  private readonly links = inject(NoteOpenLinkService);
  private readonly recheck = inject(NoteRecheckService);
  private readonly openTab = inject(OPEN_TAB);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly modal = inject(NgbModal);
  private waitingTab: OpenedTab | null = null;
  private destroyed = false;

  readonly note = input.required<NoteListItem>();
  readonly compact = input(false);
  readonly instanceHost = input<string | null>(null);
  readonly openLinksChanged = output<void>();

  protected readonly pending = signal(false);
  protected readonly readyUrl = signal<string | null>(null);
  protected readonly setUpDone = signal(false);
  protected readonly action = computed(() => {
    const action = noteOpenAction(this.note(), this.instanceHost());
    return action === 'set-up' && this.setUpDone() ? 'on-request' : action;
  });
  protected readonly accountName = computed(() => shownAccountName(this.note().sourceAccountName, this.translate));
  protected readonly setUpTitleKey = NOTE_OPEN_SET_UP_TITLE_KEY;
  protected readonly setUpLabelKey = NOTE_OPEN_SET_UP_LABEL_KEY;
  protected readonly gearIcon = faGear;
  protected readonly linkUrl = computed(() => this.readyUrl() ?? directOpenLink(this.note(), this.instanceHost()));
  protected readonly isAppLink = computed(() => this.readyUrl() === null && this.note().openLinkKind === 'App' && this.linkUrl() !== null);
  protected readonly appHref = computed<SafeUrl | null>(() => {
    const url = this.linkUrl();
    return this.isAppLink() && url !== null ? this.sanitizer.bypassSecurityTrustUrl(url) : null;
  });
  protected readonly serviceLink = computed(() => serviceEntryLink(this.note()));
  protected readonly envelope = computed(() => this.serviceLink() !== null);
  protected readonly primaryLook = computed(() => !this.compact() && !this.envelope());
  protected readonly serviceVaultKey = computed(() => vaultServiceKeyOf(this.note()));
  protected readonly directVaultKey = computed(() => (this.readyUrl() === null ? (VAULT_CHAT_SERVICE_KEYS.get(this.note().platform) ?? null) : null));
  protected readonly envelopeIcon = faEnvelope;
  protected readonly keys = computed(() => noteOpenKeys(this.note()));
  protected readonly iconSize = computed(() => (this.compact() ? NOTE_OPEN_COMPACT_ICON_SIZE : NOTE_OPEN_CARD_ICON_SIZE));

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.destroyed = true;
      this.waitingTab?.close();
    });
  }

  focusControl(): boolean {
    const control = this.element.nativeElement.querySelector<HTMLElement>(CONTROL_SELECTOR);
    if (control === null) return false;
    control.focus();
    return control.ownerDocument.activeElement === control;
  }

  protected originalOpened(): void {
    this.recheck.noteOpened(this.note());
  }

  protected openOnRequest(): void {
    if (this.pending()) return;
    this.originalOpened();
    this.waitingTab = this.openTab();
    if (this.waitingTab !== null) this.waitingTab.opener = null;
    this.pending.set(true);
    this.links
      .resolve(this.note().messageRefId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result) => this.finish(result));
  }

  protected setUp(): void {
    const note = this.note();
    const request: DeviceCodeDialogRequest = {
      mode: 'open-links',
      accountId: note.sourceAccountId,
      displayName: this.accountName(),
      ask: true,
      openMailAfter: true,
    };
    const dialog = openGuardedDialog(this.modal, DeviceCodeDialogComponent, {
      injector: this.injector,
      titleId: NOTE_OPEN_SET_UP_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      staticBackdrop: true,
      dismissWhenOwnerEnds: false,
      canLeave: (signIn) => signIn.allowDismiss(),
      configure: (signIn) => signIn.configure(request),
    });
    dialog.result.then(
      (result: DeviceCodeDialogResult) => this.afterSetUp(result),
      () => undefined,
    );
  }

  private afterSetUp(result: DeviceCodeDialogResult): void {
    if (this.destroyed) return;
    if (result.completion?.openLinksEnabled === true) {
      this.setUpDone.set(true);
      this.openOnRequest();
      this.openLinksChanged.emit();
      return;
    }
    if (result.followUp === 'declined-open-links') {
      this.toast.showSuccess(this.translate.instant(NOTE_OPEN_LINKS_DECLINED_KEY, { name: this.accountName() }));
      this.openLinksChanged.emit();
    }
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
    const selector = this.envelope() ? ENVELOPE_SELECTOR : CONTROL_SELECTOR;
    afterNextRender(() => this.element.nativeElement.querySelector<HTMLElement>(selector)?.focus(), { injector: this.injector });
  }
}
