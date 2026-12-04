// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog that connects a Misskey server, or connects a stored account again, through the server's own consent page (MiAuth) and
 * without any token to copy or paste: step one says what Distill reads (mentions, replies, quotes, direct notes and one-to-one chat
 * messages; reactions and everything else are ignored), that it never writes or marks anything as read, that there is no token field
 * on purpose, and what an AI gets in the mode "Summarise with AI"; it asks for the server (a host name or an https address of it,
 * checked before sending by the rule of the API), an optional name and the processing mode with the preview switch. Step two shows
 * the consent page as an icon link with a tooltip that opens a new tab (only the link the service checked; the address itself is
 * shown nowhere else, because it holds the session), the hint which two permissions to allow, the time still left (outside the live
 * region) and the status in a live region; the dialog notices the approval by itself (Distill polls only its own backend). Because
 * Misskey answers a refusal like "not yet", a refusal shows only when the time runs out ("ran out or refused"). "Try again" and "start
 * again" are icons with a tooltip. Closing while the attempt waits abandons it and tells the API; while a request to the API is
 * open, closing waits for its answer, so a server that was just connected is not lost. When the session ends or the page behind the
 * dialog ends, the dialog closes by itself. Open it with openGuardedDialog, the page's injector, a static backdrop,
 * dismissWhenOwnerEnds false and canLeave = allowDismiss(), and configure() it.
 * @param request - New server or the renewal of a stored account; set by configure()
 * @param server - The text of the server field
 * @param displayName - The typed name of the account; empty = the name of the server
 * @param mode - The chosen processing mode
 * @param previewEnabled - The preview switch
 * @param serverErrorKey - i18n key of a problem with the server found before sending; null when there is none
 * @param closing - True when closing was asked while a request was open
 * @param consentShown - True once the owner went on to the consent step, so a restart keeps showing that step while it asks again
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, Injector, signal, untracked } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { MAILBOX_GONE_KEY } from '../../../../application/mailboxes/mailbox-text-keys.constants';
import { MisskeyAuthorisationService } from '../../../../application/misskey/misskey-authorisation.service';
import { MISSKEY_RESTARTABLE_KEYS } from '../../../../application/misskey/misskey-text-keys.constants';
import { LanguageService } from '../../../../application/preferences/language.service';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import { MisskeyConstants } from '../../../../domain/constants/misskey.constants';
import { DISTILL_MODE, NOTIFY_ONLY_MODE } from '../../../../domain/constants/source-kinds.constants';
import { countdownText } from '../../../../domain/helpers/countdown.helper';
import { forumHostOf } from '../../../../domain/helpers/discourse-activation-url.helper';
import { formatDuration } from '../../../../domain/helpers/duration-format.helper';
import { misskeyServerErrorKey } from '../../../../domain/helpers/misskey-server.helper';
import { SourceProcessingMode } from '../../../../domain/models/mailboxes/source-processing-mode.type';
import { IconOpenExternalComponent } from '../../../icons/icon-open-external.component';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { ProcessingModeChoiceComponent } from '../processing-mode-choice/processing-mode-choice.component';
import { MISSKEY_DISTILL_HINT_KEY } from '../processing-mode-text-keys.constants';
import { MISSKEY_ADD_ICONS, MISSKEY_ADD_LINK_ICON_SIZE } from './misskey-add-icons.constants';
import { MisskeyAddRequest } from './misskey-add-request.type';
import { MisskeyAddResult } from './misskey-add-result.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

type MisskeyAddStep = 'form' | 'consent' | 'done';

const SERVER_ID = 'misskey-add-server';
const FINISH_ID = 'misskey-add-finish';
const HEADING_ID = 'misskey-add-heading';
const CHECKING_KEY = 'misskey-add.checking';
const WAITING_KEY = 'misskey-add.status.waiting';
const RETRYING_KEY = 'misskey-add.status.retrying';
const SLOWED_KEY = 'misskey-add.status.slowed';
const CLOSING_KEY = 'misskey-add.status.closing';
const NO_WAIT = '';

@Component({
  selector: 'app-misskey-add-dialog',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, IconOpenExternalComponent, ProcessingModeChoiceComponent, ExplanationComponent],
  providers: [MisskeyAuthorisationService],
  templateUrl: './misskey-add-dialog.component.html',
  styleUrl: './misskey-add-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MisskeyAddDialogComponent {
  readonly auth = inject(MisskeyAuthorisationService);
  readonly language = inject(LanguageService).language;
  readonly icons = MISSKEY_ADD_ICONS;
  readonly linkIconSize = MISSKEY_ADD_LINK_ICON_SIZE;
  private readonly page = inject(MailboxesPageService);
  private readonly activeModal = inject(NgbActiveModal);
  private readonly hostElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly injector = inject(Injector);
  private left = false;
  private sentName = '';

  readonly nameMaxLength = MailboxLimits.NAME_MAX_LENGTH;
  readonly serverMaxLength = MisskeyConstants.SERVER_MAX_LENGTH;
  readonly notifyOnlyMode = NOTIFY_ONLY_MODE;
  readonly distillHintKey = MISSKEY_DISTILL_HINT_KEY;

  readonly request = signal<MisskeyAddRequest>({ mode: 'new' });
  readonly server = signal('');
  readonly displayName = signal('');
  readonly mode = signal<SourceProcessingMode>(DISTILL_MODE);
  readonly previewEnabled = signal(true);
  readonly serverErrorKey = signal<string | null>(null);
  readonly closing = signal(false);
  private readonly consentShown = signal(false);

  readonly busy = computed(() => this.auth.phase() === 'starting');
  readonly step = computed<MisskeyAddStep>(() => {
    const phase = this.auth.phase();
    if (phase === 'done') return 'done';
    const onForm = phase === 'idle' || (phase === 'starting' && !this.consentShown());
    return this.request().mode === 'new' && onForm ? 'form' : 'consent';
  });
  readonly serverShown = computed(() => {
    const request = this.request();
    return request.mode === 'renew' ? request.server : (forumHostOf(this.server()) ?? this.server().trim());
  });
  readonly showConsent = computed(() => this.auth.authorizeLink() !== null && (this.auth.phase() === 'waiting' || this.auth.phase() === 'connection-problem'));
  readonly countdown = computed(() => countdownText(this.auth.remainingSeconds()));
  readonly statusKey = computed(() => {
    if (this.closing()) return CLOSING_KEY;
    switch (this.auth.phase()) {
      case 'starting':
        return CHECKING_KEY;
      case 'waiting':
        if (this.auth.failures() > 0) return RETRYING_KEY;
        return this.auth.slowedDown() ? SLOWED_KEY : WAITING_KEY;
      default:
        return this.auth.messageKey();
    }
  });
  readonly refusalWait = computed(() => {
    const seconds = this.auth.refusalSeconds();
    return seconds === null ? NO_WAIT : formatDuration(seconds, this.language());
  });
  readonly canRestart = computed(() => {
    const key = this.auth.messageKey();
    const failed = this.auth.phase() === 'failed' && key !== null && MISSKEY_RESTARTABLE_KEYS.includes(key);
    const refusal = this.auth.refusalKey();
    return failed || (this.request().mode === 'renew' && this.auth.phase() === 'idle' && refusal !== null && refusal !== MAILBOX_GONE_KEY);
  });
  readonly renewed = computed(() => this.request().mode === 'renew');
  readonly doneServer = computed(() => this.auth.completion()?.server ?? this.serverShown());
  readonly doneUser = computed(() => this.auth.completion()?.userName ?? '');

  constructor() {
    effect(() => {
      const sessionEnded = this.auth.phase() === 'failed' && this.auth.messageKey() === null;
      const closeNow = this.closing() && !this.auth.requestOpen();
      if (sessionEnded || closeNow) untracked(() => this.leave());
    });
    effect(() => {
      if (this.page.gone()) untracked(() => this.cancel());
    });
    effect(() => {
      const step = this.step();
      if (step === 'form') return;
      untracked(() =>
        afterNextRender(() => this.hostElement.querySelector<HTMLElement>(`#${step === 'done' ? FINISH_ID : HEADING_ID}`)?.focus(), {
          injector: this.injector,
        }),
      );
    });
  }

  configure(request: MisskeyAddRequest): void {
    this.request.set(request);
    if (request.mode === 'renew') this.auth.startRenew(request.accountId, request.server);
  }

  setServer(value: string): void {
    this.server.set(value);
    this.serverErrorKey.set(null);
    this.auth.clearRefusal();
  }

  setDisplayName(value: string): void {
    this.displayName.set(value);
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.step() !== 'form' || this.busy()) return;
    this.auth.clearRefusal();
    const problem = misskeyServerErrorKey(this.server());
    this.serverErrorKey.set(problem);
    if (problem !== null) {
      this.hostElement.querySelector<HTMLElement>(`#${SERVER_ID}`)?.focus();
      return;
    }
    const name = this.displayName().trim();
    this.sentName = name;
    this.consentShown.set(false);
    this.auth.startNew({
      server: this.server().trim(),
      ...(name === '' ? {} : { displayName: name }),
      processingMode: this.mode(),
      notifyPreviewEnabled: this.previewEnabled(),
    });
  }

  restart(): void {
    this.consentShown.set(true);
    const request = this.request();
    if (request.mode === 'renew' && this.auth.phase() === 'idle') {
      this.auth.startRenew(request.accountId, request.server);
      return;
    }
    this.auth.restart();
  }

  allowDismiss(): boolean {
    if (this.auth.completion() !== null) {
      this.leave();
      return false;
    }
    if (!this.auth.requestOpen()) return true;
    this.closing.set(true);
    return false;
  }

  cancel(): void {
    if (this.auth.requestOpen() && this.auth.completion() === null) {
      this.closing.set(true);
      return;
    }
    this.leave();
  }

  finish(): void {
    this.leave();
  }

  private leave(): void {
    if (this.left) return;
    this.left = true;
    const completion = this.auth.completion();
    this.auth.cancel();
    if (completion?.accountId) {
      this.activeModal.close(this.resultOf(completion.accountId));
    } else {
      this.activeModal.dismiss();
    }
  }

  private resultOf(accountId: string): MisskeyAddResult {
    const request = this.request();
    if (request.mode === 'renew') return { accountId, displayName: request.displayName, renewed: true };
    return { accountId, displayName: this.sentName !== '' ? this.sentName : this.doneServer(), renewed: false };
  }
}
