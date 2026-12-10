// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog that connects a Mastodon account in three numbered steps for someone without technical knowledge: what Distill reads
 * (only what is addressed to you: mentions, replies and direct messages; it never writes, never marks anything read, what it
 * cannot see, and the rights of the key), creating the application in the own instance (numbered steps with the two exact rights
 * and a copy button; when the clipboard is missing or refuses, the dialog says to select the text and copy it by hand), and the
 * connection itself: the instance (a host name or an https address, checked before sending by the same rule as the API), the
 * access token, an optional name, the processing mode with the preview switch and the switch for messages from bots. Then one request creates the
 * account, and the last screen names the account on the instance, the mode and, when the instance did not prove that the key
 * can only read, says so. The key lives in the field only while it is typed: the field and its signal are emptied before the
 * request leaves (so also after every answer), on the way back, on cancel and when the dialog is destroyed; a key that is empty,
 * of the wrong length or with a hidden character is never sent. While the key is checked, the fields are frozen, and the
 * account gets the name that was sent; once the account exists the key signal is emptied again. Every refusal has its own
 * sentence (MastodonRefusalComponent). While the key is checked the dialog cannot be closed; once the account exists, closing
 * (also Esc) hands the result over. When the session ends or the page behind the dialog ends, the dialog closes by itself. On
 * every step change the focus moves to the heading of the new step (on the last step to "Fertig"). "Weiter" and "Zurück" name the step
 * they were shown for, so a second click before the new step is shown does not move again. Open it with openGuardedDialog, the
 * page's injector, a static backdrop, dismissWhenOwnerEnds false and canLeave = allowDismiss().
 * @param step - The step that is shown
 * @param instance - The text of the instance field
 * @param displayName - The typed name of the account; empty = the account name on the instance
 * @param token - The text of the key field; never kept after a send
 * @param mode - The chosen processing mode
 * @param previewEnabled - The preview switch
 * @param includeBotMessages - The switch for messages from bots and apps
 * @param copyState - Whether the last copy of the two rights worked
 * @param instanceErrorKey - i18n key of a problem with the instance text found before sending; null when there is none
 * @param localErrorKey - i18n key of a problem with the key found before sending; null when there is none
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  signal,
  untracked,
} from '@angular/core';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { MastodonAddFlowService } from '../../../../application/mastodon/mastodon-add-flow.service';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import { MastodonConstants } from '../../../../domain/constants/mastodon.constants';
import { NOTE_RETENTION_DAYS } from '../../../../domain/constants/note-state.constants';
import { DISTILL_MODE, NOTIFY_ONLY_MODE } from '../../../../domain/constants/source-kinds.constants';
import { mastodonInstanceErrorKey } from '../../../../domain/helpers/mastodon-instance.helper';
import { mastodonTokenErrorKey } from '../../../../domain/helpers/mastodon-token.helper';
import { mastodonTokenIdentity } from '../../../../domain/helpers/secret-identity.helper';
import { SourceProcessingMode } from '../../../../domain/models/mailboxes/source-processing-mode.type';
import { MastodonAccountCreated } from '../../../../domain/models/mastodon/mastodon-account-created.interface';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../../shared/username-hint/username-hint.component';
import { BotMessagesSwitchComponent } from '../bot-messages-switch/bot-messages-switch.component';
import { CopyState } from '../../../shared/device-code-dialog/copy-state.type';
import { copyTextToClipboard } from '../../../shared/clipboard/copy-text-to-clipboard.helper';
import { MastodonRefusalComponent } from '../mastodon-refusal/mastodon-refusal.component';
import { ProcessingModeChoiceComponent } from '../processing-mode-choice/processing-mode-choice.component';
import { MASTODON_BOT_MESSAGES_HINT_KEY, MASTODON_DISTILL_HINT_KEY } from '../processing-mode-text-keys.constants';
import { MastodonAddResult } from './mastodon-add-result.interface';
import { MastodonAddStep } from './mastodon-add-step.type';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const NUMBERED_STEPS: readonly MastodonAddStep[] = ['about', 'create', 'connect'];
const DONE_STEP: MastodonAddStep = 'done';
const HEADING_ID = 'mastodon-add-step-heading';
const FINISH_ID = 'mastodon-add-finish';
const STEP_FOCUS_IDS: Partial<Record<MastodonAddStep, string>> = {
  about: HEADING_ID,
  create: HEADING_ID,
  connect: HEADING_ID,
  done: FINISH_ID,
};

@Component({
  selector: 'app-mastodon-add-dialog',
  imports: [
    TranslateModule,
    PasswordInputComponent,
    UsernameHintComponent,
    ProcessingModeChoiceComponent,
    BotMessagesSwitchComponent,
    MastodonRefusalComponent,
    ExplanationComponent,
  ],
  providers: [MastodonAddFlowService],
  templateUrl: './mastodon-add-dialog.component.html',
  styleUrl: './mastodon-add-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MastodonAddDialogComponent {
  readonly flow = inject(MastodonAddFlowService);
  private readonly page = inject(MailboxesPageService);
  private readonly activeModal = inject(NgbActiveModal);
  private left = false;
  private sentName = '';

  readonly nameMaxLength = MailboxLimits.NAME_MAX_LENGTH;
  readonly retentionParams = { days: NOTE_RETENTION_DAYS };
  readonly tokenMaxLength = MastodonConstants.TOKEN_MAX_LENGTH;
  readonly instanceMaxLength = MastodonConstants.INSTANCE_MAX_LENGTH;
  readonly totalSteps = NUMBERED_STEPS.length;
  readonly notifyOnlyMode = NOTIFY_ONLY_MODE;
  readonly distillHintKey = MASTODON_DISTILL_HINT_KEY;
  readonly botHintKey = MASTODON_BOT_MESSAGES_HINT_KEY;

  readonly step = signal<MastodonAddStep>(NUMBERED_STEPS[0]);
  readonly instance = signal('');
  readonly displayName = signal('');
  readonly token = signal('');
  readonly mode = signal<SourceProcessingMode>(DISTILL_MODE);
  readonly previewEnabled = signal(true);
  readonly includeBotMessages = signal(true);
  readonly copyState = signal<CopyState>('idle');
  readonly instanceErrorKey = signal<string | null>(null);
  readonly localErrorKey = signal<string | null>(null);

  readonly busy = this.flow.busy;
  readonly stepNumber = computed(() => NUMBERED_STEPS.indexOf(this.step()) + 1);
  readonly tokenIdentity = computed(() => mastodonTokenIdentity(this.displayName() || this.instance()));
  readonly tokenInvalid = computed(() => this.localErrorKey() !== null || this.flow.refusal() !== null);

  constructor() {
    effect(() => {
      if (this.flow.sessionEnded() || this.page.gone()) untracked(() => this.leave());
    });
    effect(() => {
      if (this.flow.created() === null) return;
      untracked(() => {
        this.token.set('');
        this.step.set(DONE_STEP);
      });
    });
    inject(DestroyRef).onDestroy(() => this.token.set(''));
    this.focusEachNewStep();
  }

  private focusEachNewStep(): void {
    const hostElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const injector = inject(Injector);
    let firstStep = true;
    effect(() => {
      const step = this.step();
      if (firstStep) {
        firstStep = false;
        return;
      }
      const id = STEP_FOCUS_IDS[step];
      if (id === undefined) return;
      afterNextRender(() => hostElement.querySelector<HTMLElement>(`#${id}`)?.focus(), { injector });
    });
  }

  setInstance(value: string): void {
    this.instance.set(value);
    this.instanceErrorKey.set(null);
  }

  setDisplayName(value: string): void {
    this.displayName.set(value);
  }

  checkInstance(): void {
    this.instanceErrorKey.set(this.instance().trim() === '' ? null : mastodonInstanceErrorKey(this.instance()));
  }

  next(from: MastodonAddStep): void {
    if (from !== this.step()) return;
    const index = NUMBERED_STEPS.indexOf(from);
    if (index >= 0 && index < NUMBERED_STEPS.length - 1) this.step.set(NUMBERED_STEPS[index + 1]);
  }

  back(from: MastodonAddStep): void {
    if (this.flow.busy() || from !== this.step()) return;
    this.token.set('');
    this.localErrorKey.set(null);
    this.instanceErrorKey.set(null);
    this.flow.clearRefusal();
    const index = NUMBERED_STEPS.indexOf(this.step());
    if (index > 0) this.step.set(NUMBERED_STEPS[index - 1]);
  }

  copyScopes(): void {
    this.copyState.set('idle');
    void copyTextToClipboard(MastodonConstants.SCOPES_TEXT).then((copied) => this.copyState.set(copied ? 'copied' : 'failed'));
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.flow.busy() || this.flow.created() !== null) return;
    const typed = this.token();
    this.token.set('');
    this.flow.clearRefusal();
    const instanceProblem = mastodonInstanceErrorKey(this.instance());
    const tokenProblem = mastodonTokenErrorKey(typed);
    this.instanceErrorKey.set(instanceProblem);
    this.localErrorKey.set(tokenProblem);
    if (instanceProblem !== null || tokenProblem !== null) return;
    const name = this.displayName().trim();
    this.sentName = name;
    this.flow.create({
      instance: this.instance().trim(),
      accessToken: typed.trim(),
      ...(name === '' ? {} : { displayName: name }),
      processingMode: this.mode(),
      notifyPreviewEnabled: this.previewEnabled(),
      includeBotMessages: this.includeBotMessages(),
    });
  }

  allowDismiss(): boolean {
    if (this.flow.busy()) return false;
    if (this.flow.created() !== null) {
      this.leave();
      return false;
    }
    this.token.set('');
    return true;
  }

  finish(): void {
    this.leave();
  }

  cancel(): void {
    this.leave();
  }

  private leave(): void {
    this.token.set('');
    if (this.left) return;
    this.left = true;
    const created = this.flow.created();
    if (created === null) {
      this.activeModal.dismiss();
      return;
    }
    this.activeModal.close(this.resultOf(created));
  }

  private resultOf(created: MastodonAccountCreated): MastodonAddResult {
    const sent = this.sentName;
    return { accountId: created.accountId, displayName: sent !== '' ? sent : created.acct };
  }
}
