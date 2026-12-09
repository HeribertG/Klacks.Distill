// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The small bubble of the start greeting at the assistant bar: the sentence (plain text, put into the page by interpolation only,
 * so markup or a link in a text of the model is shown as it is and never works), the icon that reads it aloud, a text of a failed
 * spoken reply, and the icon that closes it. The bubble is a status region, so a screen reader says it once when it appears. It stays
 * until it is closed, Esc is pressed, the owner types or asks, the overlay is opened (the overlay then shows the greeting as its first
 * line), or StartGreetingService closes it by itself after a while (never while it is read aloud or asks something). Closing it also ends a voice that reads it. A welcome that names a first step also asks whether
 * it should lead the owner there (for a first source: whether to start the channel guide), with two word buttons (an answer to a question, for which no icon really fits): "yes" closes the
 * bubble and opens the settings page at the AI, or for a first source the selection of the channel guide; "later" removes only the
 * question and puts the focus on the close icon. A greeting with the reminder of the channel guide loads the guide's state once and
 * names the channels still open under the sentence (never part of what is read aloud), with "continue" (closes the bubble and
 * resumes the guide) and "later" (removes only the reminder and puts the focus on the close icon). The names follow a language change.
 * @param closed - Emits when the owner closed the bubble with its icon, so the bar can take the focus back
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, Injector, output, untracked, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { FirstStepGuideService } from '../../../application/assistant/first-step-guide.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { CHANNEL_NAME_SEPARATOR } from '../../../domain/constants/channel-setup.constants';
import { GREETING_GUIDE_QUESTION_KEYS } from '../../../domain/constants/start-greeting.constants';
import { isSourceKind } from '../../../domain/constants/source-kind-list.constants';
import { channelTextKey } from '../../../domain/helpers/channel-text-key.helper';
import { GuidedFirstStep } from '../../../domain/models/assistant/guided-first-step.type';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ASSISTANT_GREETING_ICONS } from './assistant-greeting-icons.constants';
import { AssistantGreetingSpeakComponent } from './assistant-greeting-speak.component';

const SOURCE_STEP: GuidedFirstStep = 'ConnectSource';

@Component({
  selector: 'app-assistant-greeting-bubble',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, AssistantGreetingSpeakComponent],
  templateUrl: './assistant-greeting-bubble.component.html',
  styleUrl: './assistant-greeting-bubble.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantGreetingBubbleComponent {
  protected readonly greeting = inject(StartGreetingService);
  protected readonly speech = inject(AssistantSpeechService);
  protected readonly icons = ASSISTANT_GREETING_ICONS;
  protected readonly guideQuestionKeys = GREETING_GUIDE_QUESTION_KEYS;
  private readonly guide = inject(FirstStepGuideService);
  private readonly channelGuide = inject(ChannelSetupGuideService);
  private readonly translate = inject(TranslateService);
  private readonly injector = inject(Injector);
  private readonly closeButton = viewChild<ElementRef<HTMLButtonElement>>('closeButton');
  private readonly language = toSignal(this.translate.onLangChange, { initialValue: null });

  protected readonly reminderNames = computed(() => {
    const overview = this.channelGuide.overview();
    this.language();
    if (overview === null) return '';
    return overview.open
      .filter(isSourceKind)
      .map((kind) => this.translate.instant(channelTextKey(overview.channels.find((channel) => channel.kind === kind)?.nameKey)))
      .join(CHANNEL_NAME_SEPARATOR);
  });

  readonly closed = output<void>();

  constructor() {
    let loaded = false;
    effect(() => {
      if (loaded || !this.greeting.channelReminder()) return;
      loaded = true;
      untracked(() => this.channelGuide.loadOverview());
    });
  }

  protected close(): void {
    this.hide();
    this.closed.emit();
  }

  protected lead(step: GuidedFirstStep): void {
    this.hide();
    if (step === SOURCE_STEP) this.channelGuide.openSelection();
    else this.guide.lead(step);
  }

  protected later(): void {
    this.greeting.declineGuide();
    this.focusClose();
  }

  protected continueChannels(): void {
    this.hide();
    this.channelGuide.continueGuide();
  }

  protected laterChannels(): void {
    this.greeting.declineReminder();
    this.focusClose();
  }

  protected onFocusOut(event: FocusEvent): void {
    const bubble = event.currentTarget as HTMLElement;
    const next = event.relatedTarget;
    if (next instanceof Node && bubble.contains(next)) return;
    this.greeting.focusWithin(false);
  }

  private focusClose(): void {
    afterNextRender(() => this.closeButton()?.nativeElement.focus(), { injector: this.injector });
  }

  private hide(): void {
    if (this.greeting.speaking()) this.greeting.stopSpeaking();
    this.greeting.dismiss();
  }
}
