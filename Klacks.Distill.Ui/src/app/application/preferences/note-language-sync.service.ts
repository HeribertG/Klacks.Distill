// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Makes the language of the notes follow the UI language chosen in the profile: Distill writes new notes in the language
 * stored on the server, so a change of the UI language is written there too, with the daily budget left as it is. Nothing
 * is sent when the stored language already has this primary subtag (so "en-GB" stays when English is chosen). It returns
 * null when it worked, else the i18n key of the error text; a 401 returns null as well, because the sign-in page takes
 * over and says nothing.
 * Once per browser, when the first signed-in frame opens, the same check is made for the language the UI starts with
 * (alignOnce), so a note language the owner set elsewhere (for example through the assistant) is not overwritten at later
 * page loads. A marker in the preference store records that a check finished (the stored language was read and written or
 * was already right) or that the owner chose the UI language in the profile (follow). A failure, an aborted request or a 401
 * leaves no marker, so the check is tried again at the next frame.
 * @param follow - Sets the note language to the given UI language and marks the browser as aligned when that worked
 * @param alignOnce - Does the same unless the browser is already marked as aligned
 */
import { Injectable, inject } from '@angular/core';
import { catchError, map, Observable, of, switchMap, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { primaryLanguageSubtag } from '../../domain/helpers/primary-language-subtag.helper';
import { NoteLanguageAlignedValue } from '../../domain/models/preferences/note-language-aligned-value.type';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { DataSettingsService } from '../../infrastructure/api/data-settings.service';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { statusOf } from '../shared/http-status.helper';

const NOTE_LANGUAGE_ERROR_KEY = 'profile.settings.note-language-error';
const ALIGNED: NoteLanguageAlignedValue = 'aligned';

@Injectable({ providedIn: 'root' })
export class NoteLanguageSyncService {
  private readonly settings = inject(DataSettingsService);
  private readonly storage = inject(PreferenceStorageService);

  follow(language: UiLanguage): Observable<string | null> {
    return this.settings.get().pipe(
      switchMap((stored) =>
        primaryLanguageSubtag(stored.noteLanguage) === language
          ? of(void 0)
          : this.settings.update({ noteLanguage: language, dailyTokenBudget: stored.dailyTokenBudget }),
      ),
      tap(() => this.storage.write(StorageKeys.NOTE_LANGUAGE_ALIGNED, ALIGNED)),
      map((): string | null => null),
      catchError((error: unknown) => of(statusOf(error) === HttpStatus.UNAUTHORIZED ? null : NOTE_LANGUAGE_ERROR_KEY)),
    );
  }

  alignOnce(language: UiLanguage): Observable<string | null> {
    if (this.storage.read(StorageKeys.NOTE_LANGUAGE_ALIGNED) !== null) return of(null);
    return this.follow(language);
  }
}
