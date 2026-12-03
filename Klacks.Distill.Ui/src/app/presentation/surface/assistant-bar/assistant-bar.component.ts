// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The input bar of the assistant, fixed at the bottom of the main area above the footer: a text field (Enter sends, Esc hides the
 * overlay) and the icon commands send (a paper plane; while a turn runs it is replaced by stop, a square) and show or hide the
 * transcript overlay, and, while an answer is read aloud, an icon that stops the voice. When the speech recognition is ready a
 * microphone icon records the question (a second click ends the recording, Esc cancels it) and puts the recognised text into the
 * field, where the owner sends it. While the microphone listens over a spoken reply (speech interruption), the icon is in its
 * active tone and its label says so. The bar can be moved: a grip icon at its start is dragged with the mouse, a finger or a pen
 * (pointer events, so the text field and the microphone never start a drag) or moved with the arrow keys; double-click or Home
 * returns it to its default place. It always stays inside the main content area (never over the rail, header, navigation or footer), is clamped again when the
 * window changes, and its place is remembered on this device. Above (or below) the row sits the bubble of the start greeting, which the bar asks for once when it appears and which Esc, typing and asking close. The overlay itself is the transcript component, shown above the bar. The thread is read once when the bar
 * appears and forgotten when it goes away (sign-out), so a thread never stays in the memory of the page for the next owner.
 * @param text - What the owner has typed so far
 * @param overlaySide - Whether the conversation overlay opens above the row or, near the top of the window, below it
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, OnInit, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantBarPositionService } from '../../../application/assistant/assistant-bar-position.service';
import { AssistantMicrophoneService } from '../../../application/assistant/assistant-microphone.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { AssistantSpeech } from '../../../domain/constants/assistant-speech.constants';
import { ASSISTANT_MESSAGE_MAX_CHARS } from '../../../domain/constants/assistant.constants';
import { AssistantBarPosition } from '../../../domain/constants/assistant-bar-position.constants';
import { SpeechLimits } from '../../../domain/constants/speech.constants';
import { BAR_HOME, clampBarOffset, isBarHome, moveOfKey, overlayPlacementOf, shiftBarRect } from '../../../domain/helpers/assistant-bar-position.helper';
import { appendTranscript } from '../../../domain/helpers/transcript-append.helper';
import { AssistantBarDrag } from '../../../domain/models/assistant/assistant-bar-drag.interface';
import { AssistantBarOffset } from '../../../domain/models/assistant/assistant-bar-offset.interface';
import { AssistantBarRect } from '../../../domain/models/assistant/assistant-bar-rect.interface';
import { AssistantOverlaySide } from '../../../domain/models/assistant/assistant-overlay-side.type';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { AssistantGreetingBubbleComponent } from '../assistant-greeting/assistant-greeting-bubble.component';
import { AssistantTranscriptComponent } from '../assistant-transcript/assistant-transcript.component';
import { ASSISTANT_BAR_ICONS } from './assistant-bar-icons.constants';

@Component({
  selector: 'app-assistant-bar',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, AssistantTranscriptComponent, AssistantGreetingBubbleComponent],
  templateUrl: './assistant-bar.component.html',
  styleUrl: './assistant-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:resize)': 'refit()' },
})
export class AssistantBarComponent implements OnInit {
  protected readonly turns = inject(AssistantTurnService);
  protected readonly speech = inject(AssistantSpeechService);
  protected readonly mic = inject(AssistantMicrophoneService);
  private readonly greeting = inject(StartGreetingService);
  private readonly position = inject(AssistantBarPositionService);
  private readonly hostElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly field = viewChild<ElementRef<HTMLInputElement>>('field');
  private readonly row = viewChild.required<ElementRef<HTMLElement>>('row');
  private applied: AssistantBarOffset = BAR_HOME;
  private drag: AssistantBarDrag | null = null;
  private dragMoved = false;

  protected readonly icons = ASSISTANT_BAR_ICONS;
  protected readonly maxChars = ASSISTANT_MESSAGE_MAX_CHARS;
  protected readonly meterBars = Array.from({ length: SpeechLimits.LEVEL_BAR_COUNT }, (_, index) => index);
  protected readonly recordingSeconds = AssistantSpeech.RECORDING_SECONDS;
  protected readonly meterMax = SpeechLimits.LEVEL_BAR_COUNT;
  protected readonly text = signal('');
  protected readonly overlaySide = signal<AssistantOverlaySide>('above');
  protected readonly canSend = computed(() => !this.turns.running() && this.text().trim() !== '');

  constructor() {
    afterNextRender(() => this.refit());
    inject(DestroyRef).onDestroy(() => {
      this.turns.reset();
      this.greeting.reset();
      this.speech.stop();
      this.mic.cancel();
    });
    this.mic.transcripts.pipe(takeUntilDestroyed()).subscribe((spoken) => {
      this.text.update((current) => appendTranscript(current, spoken, this.maxChars));
      this.field()?.nativeElement.focus();
    });
  }

  ngOnInit(): void {
    this.turns.loadHistory();
    this.speech.refresh();
    this.mic.refresh();
    this.greeting.start();
  }

  protected refit(): void {
    this.place(this.position.offset());
  }

  protected onGripDown(event: PointerEvent): void {
    if (this.drag !== null) return;
    if (event.pointerType === 'mouse' && event.button !== AssistantBarPosition.PRIMARY_BUTTON) return;
    event.preventDefault();
    try {
      (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
    } catch {
      return;
    }
    this.dragMoved = false;
    this.drag = { pointerId: event.pointerId, startX: event.clientX, startY: event.clientY, origin: this.applied };
  }

  protected onGripMove(event: PointerEvent): void {
    const drag = this.drag;
    if (drag === null || event.pointerId !== drag.pointerId) return;
    if (event.pointerType === 'mouse' && event.buttons === 0) {
      this.endDrag();
      return;
    }
    if (event.clientX !== drag.startX || event.clientY !== drag.startY) this.dragMoved = true;
    this.position.moveTo(this.place({ x: drag.origin.x + event.clientX - drag.startX, y: drag.origin.y + event.clientY - drag.startY }));
  }

  protected onGripEnd(event: PointerEvent): void {
    if (this.drag === null || event.pointerId !== this.drag.pointerId) return;
    this.endDrag();
  }

  protected onGripDoubleClick(): void {
    if (this.dragMoved) {
      this.dragMoved = false;
      return;
    }
    this.resetPosition();
  }

  protected onGripKey(event: KeyboardEvent): void {
    if (event.ctrlKey || event.altKey || event.metaKey) return;
    if (event.key === AssistantBarPosition.RESET_KEY) {
      event.preventDefault();
      this.resetPosition();
      return;
    }
    const step = moveOfKey(event.key);
    if (step === null) return;
    event.preventDefault();
    this.position.moveTo(this.place({ x: this.applied.x + step.x, y: this.applied.y + step.y }));
    this.position.commit();
  }

  protected resetPosition(): void {
    this.position.reset();
    this.place(BAR_HOME);
  }

  protected onInput(value: string): void {
    this.greeting.dismiss();
    this.text.set(value);
    this.mic.clearMessage();
  }

  protected onEscape(): void {
    this.greeting.dismiss();
    if (this.mic.phase() === 'idle') {
      this.turns.closeOverlay();
    } else {
      this.mic.cancel();
    }
  }

  protected micLabelKey(): string {
    switch (this.mic.phase()) {
      case 'starting':
        return 'assistant.microphone.starting';
      case 'recording':
        return 'assistant.microphone.stop';
      case 'sending':
        return 'assistant.microphone.sending';
      default:
        return this.mic.listening() ? 'assistant.microphone.listening' : 'assistant.microphone.start';
    }
  }

  protected onEnter(event: Event): void {
    if ((event as KeyboardEvent).isComposing) return;
    event.preventDefault();
    this.send();
  }

  protected send(): void {
    if (!this.canSend()) return;
    const question = this.text();
    this.text.set('');
    this.greeting.dismiss();
    this.speech.prepare();
    void this.turns.send(question);
    this.field()?.nativeElement.focus();
  }

  protected focusField(): void {
    this.field()?.nativeElement.focus();
  }

  protected stopSpeaking(): void {
    this.speech.stop();
    this.field()?.nativeElement.focus();
  }

  protected stop(): void {
    this.turns.stop();
    this.field()?.nativeElement.focus();
  }

  private endDrag(): void {
    this.drag = null;
    this.position.commit();
  }

  private bounds(): AssistantBarRect {
    const area = this.hostElement.ownerDocument.getElementById(AssistantBarPosition.BOUNDS_ELEMENT_ID);
    const rect = area === null ? null : area.getBoundingClientRect();
    return rect === null
      ? { left: 0, top: 0, right: globalThis.innerWidth, bottom: globalThis.innerHeight }
      : { left: rect.left, top: rect.top, right: rect.right, bottom: rect.bottom };
  }

  private place(desired: AssistantBarOffset): AssistantBarOffset {
    const bounds = this.bounds();
    const base = shiftBarRect(this.row().nativeElement.getBoundingClientRect(), { x: -this.applied.x, y: -this.applied.y });
    const next = clampBarOffset(desired, base, bounds);
    this.applied = next;
    this.hostElement.style.transform = isBarHome(next) ? '' : `translate(${next.x}px, ${next.y}px)`;
    const placement = overlayPlacementOf(shiftBarRect(base, next), bounds);
    this.overlaySide.set(placement.side);
    this.hostElement.style.setProperty(AssistantBarPosition.OVERLAY_SPACE_VARIABLE, `${Math.round(placement.space)}px`);
    return next;
  }
}
