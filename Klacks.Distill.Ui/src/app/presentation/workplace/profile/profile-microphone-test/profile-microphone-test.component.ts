// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile "Mikrofon & Spracherkennung Test" of the profile page: the choice of the microphone (the system default or one of the
 * listed microphones, kept in the browser; the names appear after the microphone was allowed once), a check of four lines
 * (secure context, getUserMedia, a real microphone request, the speech recognition), and a recording of at most five
 * seconds with a level meter, playback and the text that the speech recognition returns for it. Commands are icons with a
 * tooltip; the state and the result are in words, never in colour alone. The hint says that the recording goes to Distill and on
 * to Klacks.Stt on this computer and is not stored; when the speech recognition is not set up, the tile says where to switch it on
 * (a link to the section "Sprache" of the settings). The page logic is in the service the tile provides, which also ends the
 * microphone, the timer and the playback with the tile.
 * @param test - The page logic of the tile
 * @param bars - The indexes of the bars of the level meter
 * @param recordingSeconds - The length limit of a recording, for the tooltip
 */
import { ChangeDetectionStrategy, Component, inject, OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { MicrophoneTestService } from '../../../../application/speech/microphone-test.service';
import { AppPaths, SETTINGS_SPEECH_FRAGMENT } from '../../../../domain/constants/app-paths.constants';
import { MICROPHONE_CHECK_NAME_KEYS } from '../../../../domain/constants/microphone-test-keys.constants';
import { SPEECH_RECORDING_SECONDS, SpeechLimits } from '../../../../domain/constants/speech.constants';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { DIAGNOSTIC_STATE_ICONS, PROFILE_MICROPHONE_ICONS } from './profile-microphone-icons.constants';

@Component({
  selector: 'app-profile-microphone-test',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, RouterLink],
  providers: [MicrophoneTestService],
  templateUrl: './profile-microphone-test.component.html',
  styleUrl: './profile-microphone-test.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileMicrophoneTestComponent implements OnInit {
  protected readonly test = inject(MicrophoneTestService);

  protected readonly icons = PROFILE_MICROPHONE_ICONS;
  protected readonly stateIcons = DIAGNOSTIC_STATE_ICONS;
  protected readonly checkNames = MICROPHONE_CHECK_NAME_KEYS;
  protected readonly bars = Array.from({ length: SpeechLimits.LEVEL_BAR_COUNT }, (_, index) => index);
  protected readonly barCount = SpeechLimits.LEVEL_BAR_COUNT;
  protected readonly recordingSeconds = { seconds: SPEECH_RECORDING_SECONDS };
  protected readonly settingsPath = `/${AppPaths.SETTINGS}`;
  protected readonly speechFragment = SETTINGS_SPEECH_FRAGMENT;

  ngOnInit(): void {
    this.test.start();
  }
}
