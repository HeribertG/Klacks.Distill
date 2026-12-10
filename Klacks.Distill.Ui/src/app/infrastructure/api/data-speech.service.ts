// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the speech routes: the settings (read and save), the status of the recognition, and the transcription.
 * transcribe sends the raw WAV bytes as the body (no multipart, no JSON) with the media type audio/wav and the language as a
 * query parameter; with correct it also asks for the AI correction (the query parameter correct=true; the server decides whether it
 * runs and falls back to the recognised text on its own). It is sent once, with no retry, because a repeated request would send the audio again. synthesize sends
 * one piece of text as JSON and gets the audio as bytes (null for the answer 204, "nothing to speak"); it is sent once too,
 * and a failure carries its error body as bytes. voiceStatus asks whether the voice can be used and what was chosen for it.
 * @param body - The new speech settings
 * @param wav - The recording as a mono 16-bit PCM WAV file
 * @param text - The piece of text to speak
 * @param language - The language of the recording or of the voice: de, en, fr or it
 * @param correct - True asks the server for the AI correction of the recognised text (the assistant microphone); false never spends tokens (the microphone test)
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { SPEECH_CORRECT_PARAMETER, SPEECH_LANGUAGE_PARAMETER, WAV_MEDIA_TYPE } from '../../domain/constants/speech.constants';
import { SpeechSettings } from '../../domain/models/speech/speech-settings.interface';
import { SpeechStatus } from '../../domain/models/speech/speech-status.interface';
import { VoiceStatus } from '../../domain/models/speech/voice-status.interface';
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

  transcribe(wav: Blob, language: UiLanguage, correct = false): Observable<TranscriptionResult> {
    return this.http.post<TranscriptionResult>(ApiRoutes.SPEECH_TRANSCRIBE, wav, {
      headers: { [CONTENT_TYPE]: WAV_MEDIA_TYPE },
      params: correct ? { [SPEECH_LANGUAGE_PARAMETER]: language, [SPEECH_CORRECT_PARAMETER]: true } : { [SPEECH_LANGUAGE_PARAMETER]: language },
    });
  }

  synthesize(text: string, language: UiLanguage): Observable<ArrayBuffer | null> {
    return this.http
      .post(ApiRoutes.SPEECH_SYNTHESIZE, { text, language }, { responseType: 'arraybuffer', observe: 'response' })
      .pipe(map((response) => (response.status === HttpStatus.NO_CONTENT || response.body === null || response.body.byteLength === 0 ? null : response.body)));
  }

  voiceStatus(): Observable<VoiceStatus> {
    return this.http.get<VoiceStatus>(ApiRoutes.SPEECH_VOICE);
  }
}
