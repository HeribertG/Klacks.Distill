// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile with the personal settings of the profile page, built like the sister product's custom-setting card: the colour
 * theme (eight themes) and the UI language, each language named in its own language. A choice applies at once and is
 * kept as a preference in the browser; a value outside the lists is ignored.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { LanguageService } from '../../../../application/preferences/language.service';
import { ThemeService } from '../../../../application/preferences/theme.service';
import { THEME_OPTIONS } from '../../../../domain/constants/theme-options.constants';
import { CORE_LANGUAGES, LANGUAGE_DISPLAY_NAMES } from '../../../../domain/constants/ui-languages.constants';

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

  readonly themes = THEME_OPTIONS;
  readonly languages = CORE_LANGUAGES;
  readonly displayNames = LANGUAGE_DISPLAY_NAMES;
  readonly selectedTheme = this.themeService.theme;
  readonly selectedLanguage = this.languageService.language;

  onThemeChanged(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const option = this.themes.find((theme) => theme.value === value);
    if (option) this.themeService.setTheme(option.value);
  }

  onLanguageChanged(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    const language = this.languages.find((code) => code === value);
    if (language) this.languageService.setLanguage(language);
  }
}
