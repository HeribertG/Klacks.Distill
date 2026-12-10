// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The overlay over the page that shows the thread with the assistant as chat bubbles: the lines of the assistant on the start
 * side with the robot avatar, the lines of the owner on the end side with the person avatar in the accent colour, an answer with
 * its simple Markdown formatting built from text nodes (ChatMarkdownComponent: bold, italic, code, lists, paragraphs; never HTML,
 * never a link) and a line of the owner as escaped plain text, each with its date and time in the UI language (the role is kept
 * as hidden text for screen readers; the round icons of a line sit below its bubble). It also shows a hint while the assistant
 * answers (with the skill it uses), a small info icon with a tooltip on an answer that holds a number although no skill ran in
 * its turn, the text of the last failure by its code, the text of a failed spoken reply, an icon to delete the whole thread
 * (after a confirmation), the start
 * greeting as the first line when there is one (outside the thread: it is not stored and not counted), an action card for each
 * proposed or executed action of this session, and an icon to hide the overlay. Below the bubble of each finished answer sits a
 * round speaker icon that reads it aloud (only while the voice is ready and spoken replies are on, and not while a turn runs, so
 * an answer that is still coming has none). It is not a chat window and takes no input; the
 * bar below it does.
 * @param turns - The state of the assistant
 */
import { ChangeDetectionStrategy, Component, afterRenderEffect, computed, ElementRef, inject, Injector, viewChild } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal, NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { LanguageService } from '../../../application/preferences/language.service';
import { ASSISTANT_ERROR_KEYS, ASSISTANT_SKILL_FALLBACK_KEY, ASSISTANT_SKILL_KEYS } from '../../../domain/constants/assistant.constants';
import { AssistantMessage } from '../../../domain/models/assistant/assistant-message.interface';
import { AssistantRole } from '../../../domain/models/assistant/assistant-role.type';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { ChatMarkdownComponent } from '../../shared/chat-markdown/chat-markdown.component';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { TimestampPipe } from '../../shared/pipes/timestamp.pipe';
import { AssistantActionCardComponent } from '../assistant-action-card/assistant-action-card.component';
import { AssistantGreetingSpeakComponent } from '../assistant-greeting/assistant-greeting-speak.component';
import { AssistantMessageSpeakComponent } from './assistant-message-speak.component';
import { ASSISTANT_TRANSCRIPT_ICONS } from './assistant-transcript-icons.constants';

const CLEAR_TITLE_KEY = 'assistant.clear.title';
const CLEAR_MESSAGE_KEY = 'assistant.clear.message';
const CLEAR_CONFIRM_KEY = 'assistant.clear.confirm';
const ROLE_USER_KEY = 'assistant.role.user';
const ROLE_ASSISTANT_KEY = 'assistant.role.assistant';
const OWNER_ROLE: AssistantRole = 'User';

@Component({
  selector: 'app-assistant-transcript',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, NgbTooltip, TimestampPipe, AssistantActionCardComponent, AssistantGreetingSpeakComponent, AssistantMessageSpeakComponent, ChatMarkdownComponent],
  templateUrl: './assistant-transcript.component.html',
  styleUrl: './assistant-transcript.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantTranscriptComponent {
  protected readonly turns = inject(AssistantTurnService);
  protected readonly speech = inject(AssistantSpeechService);
  protected readonly greeting = inject(StartGreetingService);
  protected readonly language = inject(LanguageService).language;
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly translate = inject(TranslateService);
  private readonly body = viewChild<ElementRef<HTMLElement>>('body');

  protected readonly icons = ASSISTANT_TRANSCRIPT_ICONS;
  protected readonly errorKey = computed(() => {
    const code = this.turns.errorCode();
    return code === null ? null : ASSISTANT_ERROR_KEYS[code];
  });
  protected readonly canClear = computed(() => !this.turns.running() && !this.turns.clearing() && this.turns.messages().length > 0);

  constructor() {
    afterRenderEffect(() => {
      this.turns.messages();
      this.turns.running();
      const element = this.body()?.nativeElement;
      if (element) element.scrollTop = element.scrollHeight;
    });
  }

  protected isOwn(line: AssistantMessage): boolean {
    return line.role === OWNER_ROLE;
  }

  protected isReadable(line: AssistantMessage): boolean {
    return !this.isOwn(line) && line.action === undefined && line.content.trim() !== '' && !this.turns.running();
  }

  protected roleKey(line: AssistantMessage): string {
    return this.isOwn(line) ? ROLE_USER_KEY : ROLE_ASSISTANT_KEY;
  }

  protected skillKey(skill: string): string {
    return Object.hasOwn(ASSISTANT_SKILL_KEYS, skill) ? ASSISTANT_SKILL_KEYS[skill] : ASSISTANT_SKILL_FALLBACK_KEY;
  }

  protected confirmClear(): void {
    if (!this.canClear()) return;
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: CLEAR_TITLE_KEY,
          message: this.translate.instant(CLEAR_MESSAGE_KEY),
          confirmKey: CLEAR_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => this.turns.clearHistory(),
      () => undefined,
    );
  }
}
