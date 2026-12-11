// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Mikrofon & Spracherkennung Test" of the section "Sprache" of the settings page: the choice of the microphone (the system default or one of the
 * listed microphones, kept in the browser; the names appear after the microphone was allowed once), a check of four lines
 * (secure context, getUserMedia, a real microphone request, the speech recognition), and a recording of at most five
 * seconds with a level meter, playback and the text that the speech recognition returns for it. Commands are icons with a
 * tooltip, except the start of the check, which is a button in words because no icon says it;
 * the state and the result are in words, never in colour alone. The hint says that the recording goes to Distill and on
 * to Klacks.Stt on this computer and is not stored; when the speech recognition is not set up, the card says that it is switched off
 * and that the card "Spracherkennung" next to it switches it on. The page logic is in the service the card provides, which also ends the
 * microphone, the timer and the playback with the card.
 * @param test - The page logic of the card
 * @param bars - The indexes of the bars of the level meter
 * @param recordingSeconds - The length limit of a recording, for the tooltip
 */
import { ChangeDetectionStrategy, Component, inject, OnInit } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { MicrophoneTestService } from '../../../application/speech/microphone-test.service';
import { MICROPHONE_CHECK_NAME_KEYS } from '../../../domain/constants/microphone-test-keys.constants';
import { SPEECH_RECORDING_SECONDS, SpeechLimits } from '../../../domain/constants/speech.constants';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { DIAGNOSTIC_STATE_ICONS, SPEECH_MICROPHONE_TEST_ICONS } from './speech-microphone-test-icons.constants';
import { ExplainButtonComponent } from '../../shared/explain-button/explain-button.component';

@Component({
  selector: 'app-speech-microphone-test-card',
  imports: [ExplainButtonComponent, TranslateModule, FaIconComponent, IconCommandDirective],
  providers: [MicrophoneTestService],
  templateUrl: './speech-microphone-test-card.component.html',
  styleUrl: './speech-microphone-test-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpeechMicrophoneTestCardComponent implements OnInit {
  protected readonly test = inject(MicrophoneTestService);

  protected readonly icons = SPEECH_MICROPHONE_TEST_ICONS;
  protected readonly stateIcons = DIAGNOSTIC_STATE_ICONS;
  protected readonly checkNames = MICROPHONE_CHECK_NAME_KEYS;
  protected readonly bars = Array.from({ length: SpeechLimits.LEVEL_BAR_COUNT }, (_, index) => index);
  protected readonly barCount = SpeechLimits.LEVEL_BAR_COUNT;
  protected readonly recordingSeconds = { seconds: SPEECH_RECORDING_SECONDS };

  ngOnInit(): void {
    this.test.start();
  }
}
