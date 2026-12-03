// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to change what Distill does with the messages of a chat account: the processing mode and the preview switch, each
 * with one honest sentence (ProcessingModeChoiceComponent), preset to what the API reports (a mode this UI does not know
 * starts on "Nur melden", the safe choice), and the note that the change
 * applies at once, also during a running pass, and that a message Distill noted without AI never goes to an AI later. When
 * this kind of account may not use AI, no mode is offered, one sentence says why, only the preview switch can change, and
 * NotifyOnly is always sent. A chat account (Slack, Telegram or Mastodon) also shows the switch for messages from bots and apps (in
 * both modes, never locked by the AI permission) with when a change takes effect; a Telegram account gets its own intro,
 * "summarise with AI" sentence, preview and bot texts (no threads); a Mastodon account gets its own sentence under "summarise
 * with AI" (only the one message goes to the AI) and its own bot texts; a Hacker News account gets its own sentence under "summarise with AI" (only the one reply goes to the AI) and no bot switch; a WhatsApp or Signal account never offers AI (whatever the API reports), has its own intro and preview sentence and no bot switch; a Discourse account gets its own sentence (only the one post goes to the AI) and no bot switch either; a Misskey account gets its own sentence (only the one note or chat message goes to the AI) and the bot switch with its own hint. A Telegram account that is not in "summarise with AI" and is
 * switched to it shows the warning about Telegram's terms and a checkbox first; without the checkbox the save button is off and
 * submit sends nothing (the choice is reset when the mode changes, and switching back to "only notify" needs no confirmation).
 * Saving sends the mode and the preview switch, and the bot switch only when it differs
 * from what the API reported (left out means unchanged); when it worked, a toast says so and the dialog closes; a refusal is said in the dialog; when the
 * account is gone or the session ended, the dialog closes by itself. While the request runs it cannot be closed or sent
 * again; the answer is handled only after busy is false again, because closing asks the opener, which refuses while busy()
 * is true. Open it with openGuardedDialog and the injector of the page, so it shares the page service.
 * @param target - The account with its kind, current mode, both switches and AI permission, set by configure()
 * @param mode - The chosen mode
 * @param previewEnabled - The chosen preview switch
 * @param includeBotMessages - The chosen switch for messages from bots and apps
 * @param telegramAiConfirmed - True once the user ticked that they read and understood the Telegram warning
 * @param busy - True while the change is saved
 * @param errorKey - i18n key of the reason it was not saved; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { MAILBOX_GONE_KEY } from '../../../../application/mailboxes/mailbox-text-keys.constants';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { ProcessingModeChange } from '../../../../application/mailboxes/processing-mode-change.interface';
import { DISCOURSE_KIND, DISTILL_MODE, HACKER_NEWS_KIND, MASTODON_KIND, MISSKEY_KIND, NOTIFY_ONLY_MODE, SLACK_KIND, TELEGRAM_KIND } from '../../../../domain/constants/source-kinds.constants';
import { isLinkedDeviceKind } from '../../../../domain/helpers/linked-device-network.helper';
import { SourceKind } from '../../../../domain/models/mailboxes/source-kind.type';
import { SourceProcessingMode } from '../../../../domain/models/mailboxes/source-processing-mode.type';
import { UpdateProcessingModeRequest } from '../../../../domain/models/mailboxes/update-processing-mode-request.interface';
import { ToastService } from '../../../toast/toast.service';
import { BotMessagesSwitchComponent } from '../bot-messages-switch/bot-messages-switch.component';
import { ProcessingModeChoiceComponent } from '../processing-mode-choice/processing-mode-choice.component';
import {
  AI_NOT_ALLOWED_KEY,
  BOT_MESSAGES_HINT_KEY,
  BOT_MESSAGES_TIMING_KEY,
  DISCOURSE_DISTILL_HINT_KEY,
  DISTILL_HINT_KEY,
  HACKER_NEWS_DISTILL_HINT_KEY,
  LINKED_DEVICE_PREVIEW_HINT_KEY,
  LINKED_DEVICE_PROCESSING_MODE_INTRO_KEY,
  MASTODON_BOT_MESSAGES_HINT_KEY,
  MASTODON_BOT_MESSAGES_TIMING_KEY,
  MASTODON_DISTILL_HINT_KEY,
  MISSKEY_BOT_MESSAGES_HINT_KEY,
  MISSKEY_DISTILL_HINT_KEY,
  PREVIEW_HINT_KEY,
  PROCESSING_MODE_INTRO_KEY,
  TELEGRAM_AI_UNDERSTOOD_KEY,
  TELEGRAM_AI_WARNING_KEY,
  TELEGRAM_BOT_MESSAGES_HINT_KEY,
  TELEGRAM_BOT_MESSAGES_TIMING_KEY,
  TELEGRAM_DISTILL_HINT_KEY,
  TELEGRAM_PREVIEW_HINT_KEY,
  TELEGRAM_PROCESSING_MODE_INTRO_KEY,
} from '../processing-mode-text-keys.constants';
import { ProcessingModeTarget } from './processing-mode-target.interface';

const DONE_KEY = 'processing-mode.done';
const KNOWN_MODES: readonly SourceProcessingMode[] = [DISTILL_MODE, NOTIFY_ONLY_MODE];
const CHAT_KINDS: readonly SourceKind[] = [SLACK_KIND, TELEGRAM_KIND, MASTODON_KIND, MISSKEY_KIND];

@Component({
  selector: 'app-processing-mode-dialog',
  imports: [TranslateModule, ProcessingModeChoiceComponent, BotMessagesSwitchComponent],
  templateUrl: './processing-mode-dialog.component.html',
  styleUrl: './processing-mode-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProcessingModeDialogComponent {
  private readonly page = inject(MailboxesPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  readonly activeModal = inject(NgbActiveModal);

  readonly target = signal<ProcessingModeTarget | null>(null);
  readonly mode = signal<SourceProcessingMode>(DISTILL_MODE);
  readonly previewEnabled = signal(true);
  readonly includeBotMessages = signal(true);
  readonly telegramAiConfirmed = signal(false);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly telegram = computed(() => this.target()?.kind === TELEGRAM_KIND);
  readonly mastodon = computed(() => this.target()?.kind === MASTODON_KIND);
  readonly hackerNews = computed(() => this.target()?.kind === HACKER_NEWS_KIND);
  readonly discourse = computed(() => this.target()?.kind === DISCOURSE_KIND);
  readonly misskey = computed(() => this.target()?.kind === MISSKEY_KIND);
  readonly linkedDevice = computed(() => isLinkedDeviceKind(this.target()?.kind));
  readonly aiAllowed = computed(() => !this.linkedDevice() && (this.target()?.aiAllowed ?? true));
  readonly telegramAiWarningShown = computed(
    () => this.telegram() && this.aiAllowed() && this.mode() === DISTILL_MODE && this.target()?.mode !== DISTILL_MODE,
  );
  readonly canSave = computed(() => !this.busy() && (!this.telegramAiWarningShown() || this.telegramAiConfirmed()));
  readonly telegramAiWarningKey = TELEGRAM_AI_WARNING_KEY;
  readonly telegramAiUnderstoodKey = TELEGRAM_AI_UNDERSTOOD_KEY;
  readonly botSwitchShown = computed(() => {
    const kind = this.target()?.kind;
    return kind !== undefined && CHAT_KINDS.includes(kind);
  });
  readonly introKey = computed(() => {
    if (this.linkedDevice()) return LINKED_DEVICE_PROCESSING_MODE_INTRO_KEY;
    return this.telegram() ? TELEGRAM_PROCESSING_MODE_INTRO_KEY : PROCESSING_MODE_INTRO_KEY;
  });
  readonly noAiReasonKey = AI_NOT_ALLOWED_KEY;
  readonly previewHintKey = computed(() => {
    if (this.linkedDevice()) return LINKED_DEVICE_PREVIEW_HINT_KEY;
    return this.telegram() ? TELEGRAM_PREVIEW_HINT_KEY : PREVIEW_HINT_KEY;
  });
  readonly distillHintKey = computed(() => {
    if (this.mastodon()) return MASTODON_DISTILL_HINT_KEY;
    if (this.hackerNews()) return HACKER_NEWS_DISTILL_HINT_KEY;
    if (this.discourse()) return DISCOURSE_DISTILL_HINT_KEY;
    if (this.misskey()) return MISSKEY_DISTILL_HINT_KEY;
    return this.telegram() ? TELEGRAM_DISTILL_HINT_KEY : DISTILL_HINT_KEY;
  });
  readonly botHintKey = computed(() => {
    if (this.mastodon()) return MASTODON_BOT_MESSAGES_HINT_KEY;
    if (this.misskey()) return MISSKEY_BOT_MESSAGES_HINT_KEY;
    return this.telegram() ? TELEGRAM_BOT_MESSAGES_HINT_KEY : BOT_MESSAGES_HINT_KEY;
  });
  readonly botTimingKey = computed(() => {
    if (this.mastodon() || this.misskey()) return MASTODON_BOT_MESSAGES_TIMING_KEY;
    return this.telegram() ? TELEGRAM_BOT_MESSAGES_TIMING_KEY : BOT_MESSAGES_TIMING_KEY;
  });

  configure(target: ProcessingModeTarget): void {
    this.target.set(target);
    this.mode.set(KNOWN_MODES.includes(target.mode) ? target.mode : NOTIFY_ONLY_MODE);
    this.previewEnabled.set(target.notifyPreviewEnabled);
    this.includeBotMessages.set(target.includeBotMessages);
  }

  chooseMode(mode: SourceProcessingMode): void {
    this.mode.set(mode);
    this.telegramAiConfirmed.set(false);
  }

  cancel(): void {
    this.activeModal.dismiss();
  }

  submit(event: Event): void {
    event.preventDefault();
    const target = this.target();
    if (target === null || !this.canSave()) return;
    this.errorKey.set(null);
    this.busy.set(true);
    this.page
      .changeProcessingMode(target.accountId, this.requestFor(target))
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe((change) => {
        this.busy.set(false);
        this.finish(change, target);
      });
  }

  private requestFor(target: ProcessingModeTarget): UpdateProcessingModeRequest {
    const mode = this.aiAllowed() ? this.mode() : NOTIFY_ONLY_MODE;
    const request: UpdateProcessingModeRequest = { mode, notifyPreviewEnabled: this.previewEnabled() };
    const includeBotMessages = this.includeBotMessages();
    if (!this.botSwitchShown() || includeBotMessages === target.includeBotMessages) return request;
    return { ...request, includeBotMessages };
  }

  private finish(change: ProcessingModeChange, target: ProcessingModeTarget): void {
    if (change.stored) {
      this.toast.showSuccess(this.translate.instant(DONE_KEY, { name: target.displayName }));
      this.activeModal.close(true);
      return;
    }
    if (change.errorKey === null || change.errorKey === MAILBOX_GONE_KEY) {
      this.activeModal.dismiss();
      return;
    }
    this.errorKey.set(change.errorKey);
  }
}
