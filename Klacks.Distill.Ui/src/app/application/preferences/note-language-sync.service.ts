// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Makes the language of the notes follow the UI language: it reports the UI language to the server, which writes it as the
 * note language only while the owner has not chosen a note language (through the assistant or a changed note
 * language in the settings). The server decides, so the report is safe at every start of the signed-in frame and after
 * every change of the UI language in the profile; nothing is kept in the browser. It returns null when it worked, else the
 * i18n key of the error text; a 401 returns null as well, because the sign-in page takes over and says nothing.
 * @param follow - Reports the given UI language to the server
 */
import { Injectable, inject } from '@angular/core';
import { catchError, map, Observable, of } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { DataSettingsService } from '../../infrastructure/api/data-settings.service';
import { statusOf } from '../shared/http-status.helper';

const NOTE_LANGUAGE_ERROR_KEY = 'profile.settings.note-language-error';

@Injectable({ providedIn: 'root' })
export class NoteLanguageSyncService {
  private readonly settings = inject(DataSettingsService);

  follow(language: UiLanguage): Observable<string | null> {
    return this.settings.followUiLanguage({ language }).pipe(
      map((): string | null => null),
      catchError((error: unknown) => of(statusOf(error) === HttpStatus.UNAUTHORIZED ? null : NOTE_LANGUAGE_ERROR_KEY)),
    );
  }
}
