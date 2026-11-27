// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Applies the colour theme: the stored choice, else the system preference (dark or light); an unknown stored value counts
 * as no choice and nothing is written at start. Sets data-theme on the html element, which color-themes.scss reads. The
 * eight themes and their order are those of the sister product (THEME_OPTIONS).
 * @param theme - The theme in use
 * @param mode - The theme to switch to with setTheme; it is stored as the owner's choice
 */
import { DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { THEME_OPTIONS } from '../../domain/constants/theme-options.constants';
import { ThemeMode } from '../../domain/models/preferences/theme-mode.type';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';

const THEME_ATTRIBUTE = 'data-theme';
const DARK_QUERY = '(prefers-color-scheme: dark)';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly document = inject(DOCUMENT);

  readonly theme = signal<ThemeMode>(this.resolveInitial());

  start(): void {
    this.apply(this.theme());
  }

  setTheme(mode: ThemeMode): void {
    this.storage.write(StorageKeys.THEME, mode);
    this.apply(mode);
  }

  private resolveInitial(): ThemeMode {
    const stored = this.storage.read(StorageKeys.THEME);
    const known = THEME_OPTIONS.find((option) => option.value === stored);
    if (known) return known.value;
    return this.document.defaultView?.matchMedia?.(DARK_QUERY).matches ? 'dark' : 'light';
  }

  private apply(theme: ThemeMode): void {
    this.document.documentElement.setAttribute(THEME_ATTRIBUTE, theme);
    this.theme.set(theme);
  }
}
