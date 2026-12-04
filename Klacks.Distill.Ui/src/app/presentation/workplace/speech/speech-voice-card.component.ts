// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Sprachausgabe" of the section "Sprache" of the settings page: the switch that lets the assistant read its answers aloud
 * (on by default), the choice of the voice among the ten voices, the label "computer-generated voice", the state of the voice
 * (ready, not set up, voice model not installed, the service does not answer) with an icon command to ask again, and an icon
 * command that plays a sample sentence (it works with the switch off, as soon as the voice is ready). The switch and the voice
 * are saved at once, one at a time; a refusal puts the control back and shows its text, a success shows a toast. The text of a
 * sample goes only to the service of the recognition card, like every spoken text. The card provides the page service.
 * The switch for speech interruption (speaking over a spoken reply stops it and starts a recording; off by default) is a
 * preference of this browser, not of the server: it is stored at once, without a request or a toast. Switching it on asks for
 * the microphone once; refused or failed, the switch stays off and a text says why.
 * @param busy - A save is running
 * @param errorKey - i18n key of the refusal of the last save; null when there is none
 * @param bargeInDenied - Switching speech interruption on failed, because the microphone was not allowed
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { SpeechInputPreferencesService } from '../../../application/speech/speech-input-preferences.service';
import { SpeechVoicePageService } from '../../../application/speech/speech-voice-page.service';
import { COMMON_SAVED_KEY } from '../../../domain/constants/common-keys.constants';
import { DEFAULT_REPLY_VOICE, SAMPLE_TEXT_KEY, SPEECH_VOICE_OPTIONS } from '../../../domain/constants/speech-voices.constants';
import { voiceStatusTextKey } from '../../../domain/helpers/voice-status-text.helper';
import { VoiceSettingsUpdate } from '../../../domain/models/speech/voice-settings-update.interface';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ToastService } from '../../toast/toast.service';
import { SPEECH_VOICE_ICONS } from './speech-voice-icons.constants';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';

@Component({
  selector: 'app-speech-voice-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, ExplanationComponent],
  providers: [SpeechVoicePageService],
  templateUrl: './speech-voice-card.component.html',
  styleUrl: './speech-voice-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpeechVoiceCardComponent {
  protected readonly page = inject(SpeechVoicePageService);
  protected readonly preferences = inject(SpeechInputPreferencesService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly icons = SPEECH_VOICE_ICONS;
  protected readonly voices = SPEECH_VOICE_OPTIONS;
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly bargeInDenied = signal(false);

  protected readonly selectedVoice = computed(() => this.page.settings()?.replyVoice ?? DEFAULT_REPLY_VOICE);
  protected readonly statusTextKey = computed(() => voiceStatusTextKey(this.page.voice()));
  protected readonly voiceReady = computed(() => this.page.voice()?.ready === true);

  protected onReplies(input: HTMLInputElement): void {
    const stored = this.page.settings()?.spokenReplies ?? true;
    this.save({ spokenReplies: input.checked }, () => (input.checked = stored));
  }

  protected onVoice(select: HTMLSelectElement): void {
    const stored = this.selectedVoice();
    const chosen = this.voices.find((voice) => voice.id === select.value);
    if (chosen === undefined) {
      select.value = stored;
      return;
    }
    this.save({ replyVoice: chosen.id }, () => (select.value = stored));
  }

  protected async onBargeIn(input: HTMLInputElement): Promise<void> {
    const wanted = input.checked;
    this.bargeInDenied.set(false);
    const on = await this.preferences.switchBargeIn(wanted);
    input.checked = on;
    this.bargeInDenied.set(wanted && !on);
  }

  protected playSample(): void {
    if (!this.voiceReady()) return;
    this.page.playSample(this.translate.instant(SAMPLE_TEXT_KEY));
  }

  protected stopSample(): void {
    this.page.stopSample();
  }

  private save(update: VoiceSettingsUpdate, revert: () => void): void {
    if (this.busy() || this.page.settings() === null) {
      revert();
      return;
    }
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .saveVoice(update)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        this.errorKey.set(result.errorKey);
        if (result.errorKey !== null) {
          revert();
          return;
        }
        this.toast.showSuccess(this.translate.instant(COMMON_SAVED_KEY));
      });
  }
}
