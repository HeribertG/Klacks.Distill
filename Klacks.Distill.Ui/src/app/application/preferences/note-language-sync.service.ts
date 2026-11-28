// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Makes the language of the notes follow the UI language chosen in the profile: Distill writes new notes in the language
 * stored on the server, so a change of the UI language is written there too, with the daily budget left as it is. Nothing
 * is sent when the stored language already has this primary subtag (so "en-GB" stays when English is chosen). It returns
 * null when it worked, else the i18n key of the error text; a 401 returns null as well, because the sign-in page takes
 * over and says nothing.
 * @param follow - Sets the note language to the given UI language
 */
import { Injectable, inject } from '@angular/core';
import { catchError, map, Observable, of, switchMap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { primaryLanguageSubtag } from '../../domain/helpers/primary-language-subtag.helper';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { DataSettingsService } from '../../infrastructure/api/data-settings.service';
import { statusOf } from '../shared/http-status.helper';

const NOTE_LANGUAGE_ERROR_KEY = 'profile.settings.note-language-error';

@Injectable({ providedIn: 'root' })
export class NoteLanguageSyncService {
  private readonly settings = inject(DataSettingsService);

  follow(language: UiLanguage): Observable<string | null> {
    return this.settings.get().pipe(
      switchMap((stored) =>
        primaryLanguageSubtag(stored.noteLanguage) === language
          ? of(void 0)
          : this.settings.update({ noteLanguage: language, dailyTokenBudget: stored.dailyTokenBudget }),
      ),
      map((): string | null => null),
      catchError((error: unknown) => of(statusOf(error) === HttpStatus.UNAUTHORIZED ? null : NOTE_LANGUAGE_ERROR_KEY)),
    );
  }
}
