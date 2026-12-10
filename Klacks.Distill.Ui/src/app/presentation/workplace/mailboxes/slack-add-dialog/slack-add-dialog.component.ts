// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog that connects a Slack account in four numbered steps for someone without technical knowledge: what Distill reads
 * (with the earlier messages it reads as context, that it never sends anything in Slack or marks anything there as read,
 * and everything the key of the app would technically allow),
 * creating and installing the app at Slack from the text Distill gives (a note above says to skip creating an app that already
 * exists, e.g. from an earlier installation, and to copy its user token instead) (copied with one button; when the clipboard is
 * missing or refuses, the text in the read-only field is selected and the dialog says to press Ctrl+C), opening its
 * settings, and pasting the key together with the processing mode, the preview switch and the switch for messages from bots
 * and apps (on by default, in both modes). Then one request creates the account, and the last screen
 * names the workspace and the Slack user (only the workspace when Slack gave no user name). The link to Slack's app page is a fixed address and opens in a new tab without
 * opener and referrer. The key lives in the field only while it is typed: the field and its signal are emptied before the
 * request leaves (so also after every answer), on the way back, on cancel and when the dialog is destroyed; a key that is
 * empty or not a user token ("xoxp-") is never sent. While the key is checked, the key and name fields are frozen, and the
 * account gets the name that was sent; once the account exists the key signal is emptied again. Every refusal has its own sentence (SlackRefusalComponent). While the
 * key is checked the dialog cannot be closed; once the account exists, closing (also Esc) hands the result over. When the
 * session ends or the page behind the dialog ends, the dialog closes by itself. On every step change the focus moves to
 * the heading of the new step (on the key step into the key field, on the last step to "Fertig"). "Weiter" and "Zurück"
 * name the step they were shown for, so a second click before the new step is shown does not move again. Open it with
 * openGuardedDialog, the page's injector, a static backdrop, dismissWhenOwnerEnds false and canLeave = allowDismiss().
 * @param step - The step that is shown
 * @param displayName - The typed name of the account; empty = the name of the workspace
 * @param token - The text of the key field; never kept after a send
 * @param mode - The chosen processing mode
 * @param previewEnabled - The preview switch
 * @param includeBotMessages - The switch for messages from bots and apps
 * @param copyState - Whether the last copy of the text for Slack worked
 * @param localErrorKey - i18n key of a problem found before sending; null when there is none
 * @param workspaceLabel - The name of the new workspace as the list will show it; null when there is none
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
  viewChild,
} from '@angular/core';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { SlackAddFlowService } from '../../../../application/slack/slack-add-flow.service';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import { SlackConstants } from '../../../../domain/constants/slack.constants';
import { DISTILL_MODE, NOTIFY_ONLY_MODE } from '../../../../domain/constants/source-kinds.constants';
import { slackAccountName } from '../../../../domain/helpers/account-name.helper';
import { slackTokenIdentity } from '../../../../domain/helpers/secret-identity.helper';
import { slackTokenErrorKey } from '../../../../domain/helpers/slack-token.helper';
import { SourceProcessingMode } from '../../../../domain/models/mailboxes/source-processing-mode.type';
import { SlackAccountCreated } from '../../../../domain/models/slack/slack-account-created.interface';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { ShownAccountNamePipe } from '../../../shared/pipes/shown-account-name.pipe';
import { UsernameHintComponent } from '../../../shared/username-hint/username-hint.component';
import { BotMessagesSwitchComponent } from '../bot-messages-switch/bot-messages-switch.component';
import { CopyState } from '../../../shared/device-code-dialog/copy-state.type';
import { copyTextToClipboard } from '../../../shared/clipboard/copy-text-to-clipboard.helper';
import { ProcessingModeChoiceComponent } from '../processing-mode-choice/processing-mode-choice.component';
import { SlackRefusalComponent } from '../slack-refusal/slack-refusal.component';
import { SlackAddResult } from './slack-add-result.interface';
import { SlackAddStep } from './slack-add-step.type';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const NUMBERED_STEPS: readonly SlackAddStep[] = ['about', 'create', 'install', 'token'];
const DONE_STEP: SlackAddStep = 'done';
const HEADING_ID = 'slack-add-step-heading';
const FINISH_ID = 'slack-add-finish';
const STEP_FOCUS_IDS: Partial<Record<SlackAddStep, string>> = {
  about: HEADING_ID,
  create: HEADING_ID,
  install: HEADING_ID,
  done: FINISH_ID,
};

@Component({
  selector: 'app-slack-add-dialog',
  imports: [
    TranslateModule,
    PasswordInputComponent,
    UsernameHintComponent,
    ProcessingModeChoiceComponent,
    BotMessagesSwitchComponent,
    SlackRefusalComponent,
    ShownAccountNamePipe,
    ExplanationComponent,
  ],
  providers: [SlackAddFlowService],
  templateUrl: './slack-add-dialog.component.html',
  styleUrl: './slack-add-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SlackAddDialogComponent {
  readonly flow = inject(SlackAddFlowService);
  private readonly page = inject(MailboxesPageService);
  private readonly activeModal = inject(NgbActiveModal);
  private readonly manifestField = viewChild<ElementRef<HTMLTextAreaElement>>('manifestField');
  private left = false;
  private sentName = '';

  readonly appsPageUrl = SlackConstants.APPS_PAGE_URL;
  readonly nameMaxLength = MailboxLimits.NAME_MAX_LENGTH;
  readonly tokenMaxLength = SlackConstants.TOKEN_MAX_LENGTH;
  readonly totalSteps = NUMBERED_STEPS.length;
  readonly notifyOnlyMode = NOTIFY_ONLY_MODE;

  readonly step = signal<SlackAddStep>(NUMBERED_STEPS[0]);
  readonly displayName = signal('');
  readonly token = signal('');
  readonly mode = signal<SourceProcessingMode>(DISTILL_MODE);
  readonly previewEnabled = signal(true);
  readonly includeBotMessages = signal(true);
  readonly copyState = signal<CopyState>('idle');
  readonly localErrorKey = signal<string | null>(null);

  readonly busy = this.flow.busy;
  readonly stepNumber = computed(() => NUMBERED_STEPS.indexOf(this.step()) + 1);
  readonly tokenIdentity = computed(() => slackTokenIdentity(this.displayName()));
  readonly tokenInvalid = computed(() => this.localErrorKey() !== null || this.flow.refusal() !== null);
  readonly workspaceLabel = computed(() => {
    const created = this.flow.created();
    return created === null ? null : slackAccountName(created.workspaceName, created.workspaceDomain);
  });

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
    this.flow.loadManifest();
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

  setDisplayName(value: string): void {
    this.displayName.set(value);
  }

  next(from: SlackAddStep): void {
    if (from !== this.step()) return;
    const index = NUMBERED_STEPS.indexOf(from);
    if (index >= 0 && index < NUMBERED_STEPS.length - 1) this.step.set(NUMBERED_STEPS[index + 1]);
  }

  back(from: SlackAddStep): void {
    if (this.flow.busy() || from !== this.step()) return;
    this.token.set('');
    this.localErrorKey.set(null);
    this.flow.clearRefusal();
    const index = NUMBERED_STEPS.indexOf(this.step());
    if (index > 0) this.step.set(NUMBERED_STEPS[index - 1]);
  }

  copyManifest(): void {
    const text = this.flow.manifest();
    this.copyState.set('idle');
    void copyTextToClipboard(text).then((copied) => (copied ? this.copyState.set('copied') : this.copyFailed()));
  }

  private copyFailed(): void {
    this.copyState.set('failed');
    const field = this.manifestField()?.nativeElement;
    field?.focus();
    field?.select();
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.flow.busy() || this.flow.created() !== null) return;
    const typed = this.token();
    this.token.set('');
    this.flow.clearRefusal();
    const problem = slackTokenErrorKey(typed);
    this.localErrorKey.set(problem);
    if (problem !== null) return;
    const name = this.displayName().trim();
    this.sentName = name;
    this.flow.create({
      displayName: name,
      userToken: typed.trim(),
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

  private resultOf(created: SlackAccountCreated): SlackAddResult {
    const sent = this.sentName;
    return { accountId: created.accountId, displayName: slackAccountName(sent !== '' ? sent : created.workspaceName, created.workspaceDomain) };
  }
}
