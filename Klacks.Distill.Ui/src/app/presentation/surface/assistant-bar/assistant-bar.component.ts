// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The input bar of the assistant, fixed at the bottom of the main area above the footer: a text field (Enter sends, Esc hides the
 * overlay) and the icon commands send (a paper plane; while a turn runs it is replaced by stop, a square) and show or hide the
 * transcript overlay, and, while an answer is read aloud, an icon that stops the voice. When the speech recognition is ready a
 * microphone icon records the question (a second click ends the recording, Esc cancels it) and puts the recognised text into the
 * field, where the owner sends it. When the server smoothed the dictation, an icon command "Original einsetzen" puts the text
 * before the smoothing into the field instead, offered only while the field still holds exactly what the recording put there and
 * nothing was sent. While the microphone listens over a spoken reply (speech interruption), the icon is in its
 * active tone and its label says so. The bar can be moved: a grip icon at its start is dragged with the mouse, a finger or a pen
 * (pointer events, so the text field and the microphone never start a drag) or moved with the arrow keys; double-click or Home
 * returns it to its default place. It always stays inside the main content area (never over the rail, header, navigation or footer), is clamped again when the
 * window changes, and its place is remembered on this device. Above (or below) the row sits the bubble of the start greeting, which the bar asks for once when it appears and which Esc, typing and asking close. The overlay itself is the transcript component, shown above the bar. The thread is read once when the bar
 * appears and forgotten when it goes away (sign-out), so a thread never stays in the memory of the page for the next owner.
 * An angle-right button next to the grip folds the bar to a round robot icon (so it covers little of a small screen); a click on the icon
 * unfolds the bar and puts the focus in the field (folding puts it on the icon). The folded state is remembered on this device and holds on every page. Folding is
 * refused while a recording or a question runs; it closes the overlay and the greeting, ends a spoken reply and drops a listening
 * microphone, so nothing runs while the bar is folded; a question that another page asks of the assistant unfolds the bar (without moving the focus), so its answer is never hidden. The folded icon keeps to the bottom end of the main area (it is not moved
 * with the grip; the chosen place of the full bar is kept for the next unfolding) and is clamped like the row.
 * Above the greeting sits the bubble of the channel setup guide. The bar creates the guide when it appears, also folded, so the guide
 * hears every navigate request of the assistant, and asks it once whether it may open itself at this start (the guide waits while the
 * settings page is open); a view of the guide or an error of it unfolds the bar, and every unfolding returns
 * the bar to its chosen place.
 * The bar takes the questions of the explain icons (AssistantExplainService): while it is there the icons are available and wait
 * while a turn runs; a click sends the fixed question of its topic like a typed one (it unfolds a folded bar). While the conversation
 * of an explain icon in an open dialog is open, the bar lies above that dialog, so the answer is seen without closing it; it goes back
 * below dialogs when the conversation closes, the dialog closes or another dialog opens (for example the confirmation of the bar's own
 * deletion of the history). Known limit: ng-bootstrap hides everything outside an open dialog from screen readers (aria-hidden)
 * and keeps the Tab key in the dialog, so the lifted answer is seen and scrolled with the mouse, not reached by a screen reader.
 * @param text - What the owner has typed so far
 * @param overlaySide - Whether the conversation overlay opens above the row or, near the top of the window, below it
 * @param originalOffer - The field as the last smoothed recording left it and the field with the text before the smoothing; null
 *   when there is nothing to offer
 * @param canCollapse - No recording and no question runs, so the bar may be folded
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, effect, ElementRef, inject, Injector, OnInit, signal, untracked, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { map } from 'rxjs';
import { AssistantBarCollapseService } from '../../../application/assistant/assistant-bar-collapse.service';
import { AssistantBarPositionService } from '../../../application/assistant/assistant-bar-position.service';
import { AssistantExplainService } from '../../../application/assistant/assistant-explain.service';
import { AssistantMicrophoneService } from '../../../application/assistant/assistant-microphone.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { AssistantSpeech } from '../../../domain/constants/assistant-speech.constants';
import { ASSISTANT_MESSAGE_MAX_CHARS } from '../../../domain/constants/assistant.constants';
import { AssistantBarPosition } from '../../../domain/constants/assistant-bar-position.constants';
import { EXPLAIN_TOPICS } from '../../../domain/constants/explain-topics.constants';
import { SpeechLimits } from '../../../domain/constants/speech.constants';
import { BAR_HOME, clampBarOffset, isBarHome, moveOfKey, overlayPlacementOf, shiftBarRect } from '../../../domain/helpers/assistant-bar-position.helper';
import { appendTranscript } from '../../../domain/helpers/transcript-append.helper';
import { AssistantBarDrag } from '../../../domain/models/assistant/assistant-bar-drag.interface';
import { AssistantBarOffset } from '../../../domain/models/assistant/assistant-bar-offset.interface';
import { AssistantBarRect } from '../../../domain/models/assistant/assistant-bar-rect.interface';
import { AssistantOverlaySide } from '../../../domain/models/assistant/assistant-overlay-side.type';
import { OriginalTranscriptOffer } from '../../../domain/models/assistant/original-transcript-offer.interface';
import { ExplainTopic } from '../../../domain/models/assistant/explain-topic.type';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { AssistantGreetingBubbleComponent } from '../assistant-greeting/assistant-greeting-bubble.component';
import { AssistantTranscriptComponent } from '../assistant-transcript/assistant-transcript.component';
import { ChannelSetupBubbleComponent } from '../channel-setup/channel-setup-bubble.component';
import { ASSISTANT_BAR_ICONS } from './assistant-bar-icons.constants';

@Component({
  selector: 'app-assistant-bar',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, AssistantTranscriptComponent, AssistantGreetingBubbleComponent, ChannelSetupBubbleComponent],
  templateUrl: './assistant-bar.component.html',
  styleUrl: './assistant-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:resize)': 'refit()', '[class.bar-over-dialog]': 'overDialog()' },
})
export class AssistantBarComponent implements OnInit {
  protected readonly turns = inject(AssistantTurnService);
  protected readonly speech = inject(AssistantSpeechService);
  protected readonly mic = inject(AssistantMicrophoneService);
  private readonly greeting = inject(StartGreetingService);
  private readonly position = inject(AssistantBarPositionService);
  private readonly collapseState = inject(AssistantBarCollapseService);
  private readonly channelGuide = inject(ChannelSetupGuideService);
  private readonly explain = inject(AssistantExplainService);
  private readonly translate = inject(TranslateService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly hostElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly field = viewChild<ElementRef<HTMLInputElement>>('field');
  private readonly row = viewChild<ElementRef<HTMLElement>>('row');
  private readonly bubble = viewChild<ElementRef<HTMLElement>>('bubble');
  private applied: AssistantBarOffset = BAR_HOME;
  private drag: AssistantBarDrag | null = null;
  private dragMoved = false;

  protected readonly icons = ASSISTANT_BAR_ICONS;
  protected readonly maxChars = ASSISTANT_MESSAGE_MAX_CHARS;
  protected readonly meterBars = Array.from({ length: SpeechLimits.LEVEL_BAR_COUNT }, (_, index) => index);
  protected readonly recordingSeconds = AssistantSpeech.RECORDING_SECONDS;
  protected readonly meterMax = SpeechLimits.LEVEL_BAR_COUNT;
  protected readonly text = signal('');
  private readonly originalOffer = signal<OriginalTranscriptOffer | null>(null);
  protected readonly canInsertOriginal = computed(() => !this.turns.running() && this.originalOffer()?.shown === this.text());
  protected readonly overlaySide = signal<AssistantOverlaySide>('above');
  protected readonly canSend = computed(() => !this.turns.running() && this.text().trim() !== '');
  protected readonly collapsed = this.collapseState.collapsed;
  protected readonly canCollapse = computed(() => !this.turns.running() && this.mic.phase() === 'idle');
  private readonly dialogCount = toSignal(this.modal.activeInstances.pipe(map((dialogs) => dialogs.length)), { initialValue: 0 });
  private readonly explainedInDialogs = signal<number | null>(null);
  protected readonly overDialog = computed(
    () => this.turns.overlayOpen() && this.explainedInDialogs() === this.dialogCount(),
  );

  constructor() {
    afterNextRender(() => this.refit());
    this.explain.attach(this.turns.running);
    inject(DestroyRef).onDestroy(() => {
      this.explain.detach(this.turns.running);
      this.turns.reset();
      this.greeting.reset();
      this.speech.stop();
      this.mic.cancel();
    });
    effect(() => {
      if (this.collapsed() && (this.turns.running() || this.turns.overlayOpen())) untracked(() => this.reveal(false));
    });
    effect(() => {
      if (!this.overDialog() && this.explainedInDialogs() !== null) untracked(() => this.explainedInDialogs.set(null));
    });
    effect(() => {
      if (!this.collapsed()) untracked(() => afterNextRender(() => this.refit(), { injector: this.injector }));
    });
    this.explain.questions.pipe(takeUntilDestroyed()).subscribe((topic) => this.askExplanation(topic));
    this.mic.transcripts.pipe(takeUntilDestroyed()).subscribe((spoken) => {
      const current = this.text();
      const shown = appendTranscript(current, spoken.text, this.maxChars);
      this.text.set(shown);
      this.originalOffer.set(
        spoken.beforeCleanup === null ? null : { shown, original: appendTranscript(current, spoken.beforeCleanup, this.maxChars) },
      );
      this.field()?.nativeElement.focus();
    });
  }

  ngOnInit(): void {
    this.turns.loadHistory();
    this.speech.refresh();
    this.mic.refresh();
    this.channelGuide.offerAtStart();
    if (!this.collapsed()) this.greeting.start();
  }

  protected refit(): void {
    this.place(this.collapsed() ? BAR_HOME : this.position.offset());
  }

  protected fold(): void {
    if (!this.canCollapse()) return;
    this.greeting.dismiss();
    this.turns.closeOverlay();
    this.speech.stop();
    this.mic.cancel();
    this.collapseState.collapse();
    afterNextRender(
      () => {
        this.refit();
        this.bubble()?.nativeElement.focus();
      },
      { injector: this.injector },
    );
  }

  protected unfold(): void {
    this.reveal(true);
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

  protected insertOriginal(): void {
    const offer = this.originalOffer();
    if (offer === null || !this.canInsertOriginal()) return;
    this.text.set(offer.original);
    this.originalOffer.set(null);
    this.field()?.nativeElement.focus();
  }

  protected send(): void {
    if (!this.canSend()) return;
    const question = this.text();
    this.text.set('');
    this.originalOffer.set(null);
    this.greeting.dismiss();
    this.speech.prepare();
    void this.turns.send(question);
    this.field()?.nativeElement.focus();
  }

  private askExplanation(topic: ExplainTopic): void {
    const question = this.translate.instant(EXPLAIN_TOPICS[topic].questionKey) as string;
    const dialogs = this.dialogCount();
    this.explainedInDialogs.set(dialogs > 0 ? dialogs : null);
    this.greeting.dismiss();
    this.speech.prepare();
    void this.turns.send(question);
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

  private reveal(focus: boolean): void {
    this.collapseState.expand();
    afterNextRender(
      () => {
        this.refit();
        if (focus) this.focusField();
      },
      { injector: this.injector },
    );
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
    const target = (this.row() ?? this.bubble())?.nativeElement;
    if (target === undefined) return this.applied;
    const bounds = this.bounds();
    const base = shiftBarRect(target.getBoundingClientRect(), { x: -this.applied.x, y: -this.applied.y });
    const next = clampBarOffset(desired, base, bounds);
    this.applied = next;
    this.hostElement.style.transform = isBarHome(next) ? '' : `translate(${next.x}px, ${next.y}px)`;
    const placement = overlayPlacementOf(shiftBarRect(base, next), bounds);
    this.overlaySide.set(placement.side);
    this.hostElement.style.setProperty(AssistantBarPosition.OVERLAY_SPACE_VARIABLE, `${Math.round(placement.space)}px`);
    return next;
  }
}
