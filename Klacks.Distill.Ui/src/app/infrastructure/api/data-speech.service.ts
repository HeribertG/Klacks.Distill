// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the speech recognition routes: the settings (read and save), the status of the service, and the
 * transcription. transcribe sends the raw WAV bytes as the body (no multipart, no JSON) with the media type audio/wav and the
 * language as a query parameter; it is sent once, with no retry, because a repeated request would send the audio again.
 * @param body - The new speech settings
 * @param wav - The recording as a mono 16-bit PCM WAV file
 * @param language - The language of the recording: de, en, fr or it
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { SPEECH_LANGUAGE_PARAMETER, WAV_MEDIA_TYPE } from '../../domain/constants/speech.constants';
import { SpeechSettings } from '../../domain/models/speech/speech-settings.interface';
import { SpeechStatus } from '../../domain/models/speech/speech-status.interface';
import { TranscriptionResult } from '../../domain/models/speech/transcription-result.interface';
import { UpdateSpeechSettingsRequest } from '../../domain/models/speech/update-speech-settings-request.interface';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';

const CONTENT_TYPE = 'Content-Type';

@Injectable({ providedIn: 'root' })
export class DataSpeechService {
  private readonly http = inject(HttpClient);

  settings(): Observable<SpeechSettings> {
    return this.http.get<SpeechSettings>(ApiRoutes.SPEECH_SETTINGS);
  }

  updateSettings(body: UpdateSpeechSettingsRequest): Observable<void> {
    return this.http.put<void>(ApiRoutes.SPEECH_SETTINGS, body);
  }

  status(): Observable<SpeechStatus> {
    return this.http.get<SpeechStatus>(ApiRoutes.SPEECH_STATUS);
  }

  transcribe(wav: Blob, language: UiLanguage): Observable<TranscriptionResult> {
    return this.http.post<TranscriptionResult>(ApiRoutes.SPEECH_TRANSCRIBE, wav, {
      headers: { [CONTENT_TYPE]: WAV_MEDIA_TYPE },
      params: { [SPEECH_LANGUAGE_PARAMETER]: language },
    });
  }
}
