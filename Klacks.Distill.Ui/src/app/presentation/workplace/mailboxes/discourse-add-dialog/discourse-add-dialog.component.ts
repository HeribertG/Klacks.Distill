// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog that connects a Discourse forum, or connects a stored account again, without any key to copy: step one says what Distill
 * reads (mentions, replies, quotes and private messages addressed to you; likes and everything else are ignored), that it never
 * writes anything and what an AI gets in the mode "Summarise with AI", and asks for the forum (a host name or an https address of it,
 * checked before sending by the rule of the API), an optional name and the processing mode with the preview switch. Step two shows
 * the code of the device authorisation large and as plain text with a copy icon, the activation page of the forum as an icon link
 * only when it is exactly the https link of that forum (otherwise the address as plain text with a warning), the time the code is
 * still valid (outside the live region) and the status in a live region; the owner signs in at the forum and confirms there that
 * "Klacks Distill (read-only)" may only read, and the dialog notices it by itself. Copy, "try again" and "start again" are icons
 * with a tooltip. Closing while the code waits abandons the attempt and tells the API (the code simply runs out at the forum); while
 * a request to the API is open, closing waits for its answer, so a forum that was just connected is not lost. When the session ends
 * or the page behind the dialog ends, the dialog closes by itself. Open it with openGuardedDialog, the page's injector, a static
 * backdrop, dismissWhenOwnerEnds false and canLeave = allowDismiss(), and configure() it.
 * @param request - New forum or the renewal of a stored account; set by configure()
 * @param forum - The text of the forum field
 * @param displayName - The typed name of the account; empty = the name of the forum
 * @param mode - The chosen processing mode
 * @param previewEnabled - The preview switch
 * @param forumErrorKey - i18n key of a problem with the forum found before sending; null when there is none
 * @param copyState - Whether the last copy of the code worked
 * @param closing - True when closing was asked while a request was open
 * @param codeShown - True once the owner went on to the code step, so a restart keeps showing that step while it asks again
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, Injector, signal, untracked } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { DiscourseAuthorisationService } from '../../../../application/discourse/discourse-authorisation.service';
import { DISCOURSE_RESTARTABLE_KEYS } from '../../../../application/discourse/discourse-text-keys.constants';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { MAILBOX_GONE_KEY } from '../../../../application/mailboxes/mailbox-text-keys.constants';
import { LanguageService } from '../../../../application/preferences/language.service';
import { DiscourseConstants } from '../../../../domain/constants/discourse.constants';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import { DISTILL_MODE, NOTIFY_ONLY_MODE } from '../../../../domain/constants/source-kinds.constants';
import { SECONDS_PER_MINUTE } from '../../../../domain/constants/time.constants';
import { forumHostOf, safeDiscourseActivationUrl } from '../../../../domain/helpers/discourse-activation-url.helper';
import { discourseForumErrorKey } from '../../../../domain/helpers/discourse-forum.helper';
import { formatDuration } from '../../../../domain/helpers/duration-format.helper';
import { SourceProcessingMode } from '../../../../domain/models/mailboxes/source-processing-mode.type';
import { IconOpenExternalComponent } from '../../../icons/icon-open-external.component';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { CopyState } from '../device-code-dialog/copy-state.type';
import { ProcessingModeChoiceComponent } from '../processing-mode-choice/processing-mode-choice.component';
import { DISCOURSE_DISTILL_HINT_KEY } from '../processing-mode-text-keys.constants';
import { DISCOURSE_ADD_ICONS } from './discourse-add-icons.constants';
import { DiscourseAddRequest } from './discourse-add-request.type';
import { DiscourseAddResult } from './discourse-add-result.interface';

type DiscourseAddStep = 'form' | 'code' | 'done';

const FORUM_ID = 'discourse-add-forum';
const FINISH_ID = 'discourse-add-finish';
const HEADING_ID = 'discourse-add-heading';
const CHECKING_KEY = 'discourse-add.checking';
const WAITING_KEY = 'discourse-add.status.waiting';
const RETRYING_KEY = 'discourse-add.status.retrying';
const SLOWED_KEY = 'discourse-add.status.slowed';
const CLOSING_KEY = 'discourse-add.status.closing';
const TIME_PAD = 2;
const NO_WAIT = '';

@Component({
  selector: 'app-discourse-add-dialog',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, IconOpenExternalComponent, ProcessingModeChoiceComponent],
  providers: [DiscourseAuthorisationService],
  templateUrl: './discourse-add-dialog.component.html',
  styleUrl: './discourse-add-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DiscourseAddDialogComponent {
  readonly auth = inject(DiscourseAuthorisationService);
  readonly language = inject(LanguageService).language;
  readonly icons = DISCOURSE_ADD_ICONS;
  private readonly page = inject(MailboxesPageService);
  private readonly activeModal = inject(NgbActiveModal);
  private readonly hostElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly injector = inject(Injector);
  private left = false;
  private sentName = '';

  readonly nameMaxLength = MailboxLimits.NAME_MAX_LENGTH;
  readonly forumMaxLength = DiscourseConstants.FORUM_MAX_LENGTH;
  readonly notifyOnlyMode = NOTIFY_ONLY_MODE;
  readonly distillHintKey = DISCOURSE_DISTILL_HINT_KEY;

  readonly request = signal<DiscourseAddRequest>({ mode: 'new' });
  readonly forum = signal('');
  readonly displayName = signal('');
  readonly mode = signal<SourceProcessingMode>(DISTILL_MODE);
  readonly previewEnabled = signal(true);
  readonly forumErrorKey = signal<string | null>(null);
  readonly copyState = signal<CopyState>('idle');
  readonly closing = signal(false);
  private readonly codeShown = signal(false);

  readonly busy = computed(() => this.auth.phase() === 'starting');
  readonly step = computed<DiscourseAddStep>(() => {
    const phase = this.auth.phase();
    if (phase === 'done') return 'done';
    const onForm = phase === 'idle' || (phase === 'starting' && !this.codeShown());
    return this.request().mode === 'new' && onForm ? 'form' : 'code';
  });
  readonly forumShown = computed(() => {
    const request = this.request();
    return request.mode === 'renew' ? request.forum : (forumHostOf(this.forum()) ?? this.forum().trim());
  });
  readonly activationLink = computed(() => {
    const started = this.auth.started();
    return started ? safeDiscourseActivationUrl(started.activationUrl, this.forumShown()) : null;
  });
  readonly showCode = computed(() => this.auth.started() !== null && (this.auth.phase() === 'waiting' || this.auth.phase() === 'connection-problem'));
  readonly countdown = computed(() => {
    const seconds = this.auth.remainingSeconds();
    const minutes = Math.floor(seconds / SECONDS_PER_MINUTE);
    return `${minutes}:${String(seconds % SECONDS_PER_MINUTE).padStart(TIME_PAD, '0')}`;
  });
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
    const failed = this.auth.phase() === 'failed' && key !== null && DISCOURSE_RESTARTABLE_KEYS.includes(key);
    const refusal = this.auth.refusalKey();
    return failed || (this.request().mode === 'renew' && this.auth.phase() === 'idle' && refusal !== null && refusal !== MAILBOX_GONE_KEY);
  });
  readonly renewed = computed(() => this.request().mode === 'renew');
  readonly doneForum = computed(() => this.auth.completion()?.forum ?? this.forumShown());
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

  configure(request: DiscourseAddRequest): void {
    this.request.set(request);
    if (request.mode === 'renew') this.auth.startRenew(request.accountId);
  }

  setForum(value: string): void {
    this.forum.set(value);
    this.forumErrorKey.set(null);
    this.auth.clearRefusal();
  }

  setDisplayName(value: string): void {
    this.displayName.set(value);
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.step() !== 'form' || this.busy()) return;
    this.auth.clearRefusal();
    const problem = discourseForumErrorKey(this.forum());
    this.forumErrorKey.set(problem);
    if (problem !== null) {
      this.hostElement.querySelector<HTMLElement>(`#${FORUM_ID}`)?.focus();
      return;
    }
    const name = this.displayName().trim();
    this.sentName = name;
    this.copyState.set('idle');
    this.codeShown.set(false);
    this.auth.startNew({
      forum: this.forum().trim(),
      ...(name === '' ? {} : { displayName: name }),
      processingMode: this.mode(),
      notifyPreviewEnabled: this.previewEnabled(),
    });
  }

  restart(): void {
    this.copyState.set('idle');
    this.codeShown.set(true);
    const request = this.request();
    if (request.mode === 'renew' && this.auth.phase() === 'idle') {
      this.auth.startRenew(request.accountId);
      return;
    }
    this.auth.restart();
  }

  copyCode(): void {
    const code = this.auth.started()?.userCode;
    this.copyState.set('idle');
    try {
      const clipboard = globalThis.navigator?.clipboard;
      if (!code || !clipboard) {
        this.copyState.set('failed');
        return;
      }
      clipboard.writeText(code).then(
        () => this.copyState.set('copied'),
        () => this.copyState.set('failed'),
      );
    } catch {
      this.copyState.set('failed');
    }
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

  private resultOf(accountId: string): DiscourseAddResult {
    const request = this.request();
    if (request.mode === 'renew') return { accountId, displayName: request.displayName, renewed: true };
    return { accountId, displayName: this.sentName !== '' ? this.sentName : this.doneForum(), renewed: false };
  }
}
