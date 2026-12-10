// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile with the personal settings of the profile page, built like the sister product's custom-setting card: the colour
 * theme (eight themes) and the UI language, each language named in its own language. A choice applies at once and is
 * kept as a preference in the browser; a value outside the lists is ignored. New notes follow the UI language unless the
 * owner chose a note language (for example through the assistant), so a change is reported to the server too, which decides,
 * one change after the other so that the last choice is the one that stays; when that fails, an error toast says so. The notification messages follow the same language:
 * the change is sent for them too, one after the other and silently (best effort).
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { concatMap, Subject, switchMap } from 'rxjs';
import { LanguageService } from '../../../../application/preferences/language.service';
import { OwnerNotificationLanguageSyncService } from '../../../../application/owner-notifications/owner-notification-language-sync.service';
import { NoteLanguageSyncService } from '../../../../application/preferences/note-language-sync.service';
import { ThemeService } from '../../../../application/preferences/theme.service';
import { THEME_OPTIONS } from '../../../../domain/constants/theme-options.constants';
import { UiLanguage } from '../../../../domain/models/preferences/ui-language.type';
import { CORE_LANGUAGES, LANGUAGE_DISPLAY_NAMES } from '../../../../domain/constants/ui-languages.constants';
import { ToastService } from '../../../toast/toast.service';

@Component({
  selector: 'app-profile-custom-setting',
  imports: [TranslateModule],
  templateUrl: './profile-custom-setting.component.html',
  styleUrl: './profile-custom-setting.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileCustomSettingComponent {
  private readonly themeService = inject(ThemeService);
  private readonly languageService = inject(LanguageService);
  private readonly noteLanguage = inject(NoteLanguageSyncService);
  private readonly notificationLanguage = inject(OwnerNotificationLanguageSyncService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly changes = new Subject<UiLanguage>();

  readonly themes = THEME_OPTIONS;
  readonly languages = CORE_LANGUAGES;
  readonly displayNames = LANGUAGE_DISPLAY_NAMES;
  readonly selectedTheme = this.themeService.theme;
  readonly selectedLanguage = this.languageService.language;

  constructor() {
    const destroyRef = inject(DestroyRef);
    this.changes
      .pipe(
        concatMap((language) => this.notificationLanguage.follow(language)),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe();
    this.changes
      .pipe(
        concatMap((language) => this.noteLanguage.follow(language)),
        switchMap((errorKey) => (errorKey === null ? [] : this.translate.get(errorKey))),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe((text: string) => this.toast.showError(text));
  }

  onThemeChanged(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const option = this.themes.find((theme) => theme.value === value);
    if (option) this.themeService.setTheme(option.value);
  }

  onLanguageChanged(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const language = this.languages.find((code) => code === value);
    if (!language) return;
    this.languageService.setLanguage(language);
    this.changes.next(language);
  }
}
