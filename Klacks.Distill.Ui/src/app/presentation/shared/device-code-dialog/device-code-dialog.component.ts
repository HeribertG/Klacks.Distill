// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog of the Microsoft sign-in by code: shows the code large and selectable with a copy button (a refused copy is
 * said, never reported as copied), Microsoft's page as a link only when it is an https address on a Microsoft sign-in
 * domain (anything else as plain text with a warning), the validity, and the status in a live region. For such a link it
 * also offers "Code kopieren und Microsoft öffnen": one click copies the code and opens the page in a new tab (a link, so the
 * browser opens it in the same gesture; Microsoft's answer has no address with the code filled in). A hint says to type the
 * address on Microsoft's page rather than pick it from Microsoft's account list, which can fail there. It closes with the
 * result once Microsoft confirmed; in the open-links mode (the extra permission for "Open in Outlook" of an existing mailbox) it
 * explains that permission and the known first-pass message of Microsoft's page, and asks only for that permission; when the mailbox could not be checked it says so and offers the connection test.
 * Asked with ask: true (from the open icon of a note), the open-links mode first shows the setup prompt with three commands: set
 * up now (starts the sign-in), later (closes without a result) and do not ask again (stores the choice for this mailbox, then closes
 * with the follow-up 'declined-open-links'; a refusal is said in the dialog). The same prompt follows every finished sign-in of a new
 * mailbox, also one whose mail server could not be checked right then (that one keeps its "test now" beside the prompt): set up now
 * closes with the follow-up 'set-up-open-links', so the opener starts the second sign-in. With openMailAfter the closing button of a finished setup says that it opens the mail. The page service of the card
 * "Konten" is optional: opened from a note there is none, and then the dialog only closes with its opener.
 * Closing while waiting abandons the sign-in (the code simply runs out); while a question to the API is open, closing waits
 * for its answer, so a mailbox that was just created is not lost; when that answer adds the new mailbox, the dialog stays open with
 * the "Open in Outlook" offer instead of closing (the close was asked before the result was known), unless the page behind it ended. When the session ends (401) it closes by itself. Open it
 * with openGuardedDialog, the page's injector, canLeave = allowDismiss() and dismissWhenOwnerEnds false, and configure()
 * it. When the page behind the dialog ends (browser back), it closes like a click on Close: at once, or after the open
 * question is answered.
 * @param request - New mailbox, renewal or open-links setup, with the name shown in the title; set by configure()
 * @param copyState - Whether the last copy of the code worked
 * @param closing - True when closing was asked while a question was open
 * @param asking - True while the setup prompt of the open-links mode is shown and no sign-in runs
 * @param declining - True while the "do not ask again" choice is being stored
 * @param declineErrorKey - i18n key of the reason the choice was not stored; null otherwise
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { DeviceCodeSignInService } from '../../../application/mailboxes/device-code-sign-in.service';
import { MailboxesPageService } from '../../../application/mailboxes/mailboxes-page.service';
import { OpenLinksPreferenceService } from '../../../application/mailboxes/open-links-preference.service';
import { DEVICE_CODE_RESTARTABLE_KEYS } from '../../../application/mailboxes/microsoft-sign-in-text-keys.constants';
import { LanguageService } from '../../../application/preferences/language.service';
import { MICROSOFT_SIGN_IN_HOSTS } from '../../../domain/constants/microsoft-sign-in-hosts.constants';
import { safeHttpsUrl } from '../../../domain/helpers/safe-https-url.helper';
import { TimeOfDayPipe } from '../pipes/time-of-day.pipe';
import { CopyState } from './copy-state.type';
import { copyTextToClipboard } from '../clipboard/copy-text-to-clipboard.helper';
import { DeviceCodeDialogRequest } from './device-code-dialog-request.type';
import { DeviceCodeDialogResult } from './device-code-dialog-result.interface';
import { DeviceCodeFollowUp } from './device-code-follow-up.type';
import { ExplanationComponent } from '../explanation/explanation.component';

const STARTING_KEY = 'device-code.status.starting';
const WAITING_KEY = 'device-code.status.waiting';
const RETRYING_KEY = 'device-code.status.retrying';
const CLOSING_KEY = 'device-code.status.closing';

@Component({
  selector: 'app-device-code-dialog',
  imports: [TranslateModule, TimeOfDayPipe, ExplanationComponent],
  providers: [DeviceCodeSignInService],
  templateUrl: './device-code-dialog.component.html',
  styleUrl: './device-code-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DeviceCodeDialogComponent {
  readonly signIn = inject(DeviceCodeSignInService);
  readonly language = inject(LanguageService).language;
  private readonly activeModal = inject(NgbActiveModal);
  private readonly page = inject(MailboxesPageService, { optional: true });
  private readonly preference = inject(OpenLinksPreferenceService);
  private readonly destroyRef = inject(DestroyRef);
  private left = false;

  readonly request = signal<DeviceCodeDialogRequest | null>(null);
  readonly copyState = signal<CopyState>('idle');
  readonly closing = signal(false);
  readonly asking = signal(false);
  readonly declining = signal(false);
  readonly declineErrorKey = signal<string | null>(null);

  readonly verificationLink = computed(() => {
    const started = this.signIn.started();
    return started ? safeHttpsUrl(started.verificationUri, MICROSOFT_SIGN_IN_HOSTS) : null;
  });
  readonly showCode = computed(() => this.signIn.phase() === 'waiting' || this.signIn.phase() === 'connection-problem');
  readonly statusKey = computed(() => {
    if (this.closing()) return CLOSING_KEY;
    switch (this.signIn.phase()) {
      case 'starting':
        return STARTING_KEY;
      case 'waiting':
        return this.signIn.failures() > 0 ? RETRYING_KEY : WAITING_KEY;
      default:
        return this.signIn.messageKey();
    }
  });
  readonly openLinks = computed(() => this.request()?.mode === 'open-links');
  readonly offersOpenLinks = computed(
    () => this.request()?.mode === 'new' && this.signIn.phase() === 'done' && this.signIn.completion() !== null,
  );
  readonly showsPrompt = computed(() => this.asking() || this.offersOpenLinks());
  readonly opensMail = computed(() => {
    const request = this.request();
    return request?.mode === 'open-links' && request.openMailAfter === true;
  });
  readonly unverified = computed(() => this.signIn.completion()?.mailboxVerified === false);
  readonly canRestart = computed(() => {
    const key = this.signIn.messageKey();
    return this.signIn.phase() === 'failed' && key !== null && DEVICE_CODE_RESTARTABLE_KEYS.includes(key);
  });

  constructor() {
    effect(() => {
      const sessionEnded = this.signIn.phase() === 'failed' && this.signIn.messageKey() === null;
      const closeNow = this.closing() && !this.signIn.requestOpen();
      if (sessionEnded) untracked(() => this.leave(false));
      else if (closeNow) untracked(() => this.closeOrOffer());
    });
    effect(() => {
      if (this.page?.gone()) untracked(() => this.close());
    });
  }

  configure(request: DeviceCodeDialogRequest): void {
    this.request.set(request);
    if (request.mode === 'open-links' && request.ask === true) {
      this.asking.set(true);
      return;
    }
    this.restart();
  }

  setUpNow(): void {
    if (this.declining()) return;
    if (this.asking()) {
      this.asking.set(false);
      this.restart();
      return;
    }
    this.leave(false, 'set-up-open-links');
  }

  later(): void {
    if (this.declining()) return;
    this.leave(false);
  }

  dontAskAgain(): void {
    const accountId = this.promptAccountId();
    if (this.declining() || accountId === null) return;
    this.declining.set(true);
    this.declineErrorKey.set(null);
    this.preference
      .setDeclined(accountId, true)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((change) => {
        this.declining.set(false);
        if (change.stored) {
          this.leave(false, 'declined-open-links');
          return;
        }
        this.declineErrorKey.set(change.errorKey || null);
      });
  }

  restart(): void {
    const request = this.request();
    if (request === null) return;
    this.copyState.set('idle');
    if (request.mode === 'new') {
      this.signIn.startNew({ displayName: request.displayName, mailboxAddress: request.mailboxAddress });
    } else if (request.mode === 'open-links') {
      this.signIn.startOpenLinks(request.accountId);
    } else {
      this.signIn.startRenew(request.accountId);
    }
  }

  copyCode(): void {
    const code = this.signIn.started()?.userCode;
    this.copyState.set('idle');
    void copyTextToClipboard(code).then((copied) => this.copyState.set(copied ? 'copied' : 'failed'));
  }

  allowDismiss(): boolean {
    if (this.declining()) return false;
    if (this.signIn.completion() !== null) {
      this.leave(false);
      return false;
    }
    if (!this.signIn.requestOpen()) return true;
    this.closing.set(true);
    return false;
  }

  close(): void {
    if (this.signIn.requestOpen() && this.signIn.completion() === null) {
      this.closing.set(true);
      return;
    }
    this.leave(false);
  }

  testNow(): void {
    this.leave(true);
  }

  private closeOrOffer(): void {
    if (this.offersOpenLinks() && !this.page?.gone()) {
      this.closing.set(false);
      return;
    }
    this.leave(false);
  }

  private promptAccountId(): string | null {
    const request = this.request();
    if (this.asking() && request?.mode === 'open-links') return request.accountId;
    return this.offersOpenLinks() ? (this.signIn.completion()?.accountId ?? null) : null;
  }

  private leave(testConnection: boolean, followUp: DeviceCodeFollowUp = 'none'): void {
    if (this.left) return;
    this.left = true;
    const completion = this.signIn.completion();
    this.signIn.stop();
    if (completion || followUp === 'declined-open-links') {
      this.activeModal.close({ completion, testConnection, followUp } satisfies DeviceCodeDialogResult);
    } else {
      this.activeModal.dismiss();
    }
  }
}
