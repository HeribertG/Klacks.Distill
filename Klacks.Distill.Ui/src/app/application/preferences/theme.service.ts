// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Applies the light or dark theme: the stored choice, else the system preference. Sets data-theme on the html element,
 * which color-themes.scss reads.
 * @param theme - The theme in use
 */
import { DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { ThemeMode } from '../../domain/models/preferences/theme-mode.type';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';

const THEME_ATTRIBUTE = 'data-theme';
const DARK_QUERY = '(prefers-color-scheme: dark)';
const SUPPORTED: readonly ThemeMode[] = ['light', 'dark'];

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly document = inject(DOCUMENT);

  readonly theme = signal<ThemeMode>(this.resolveInitial());

  start(): void {
    this.apply(this.theme());
  }

  toggle(): void {
    const next: ThemeMode = this.theme() === 'dark' ? 'light' : 'dark';
    this.storage.write(StorageKeys.THEME, next);
    this.apply(next);
  }

  private resolveInitial(): ThemeMode {
    const stored = this.storage.read(StorageKeys.THEME);
    const known = SUPPORTED.find((theme) => theme === stored);
    if (known) return known;
    return this.document.defaultView?.matchMedia?.(DARK_QUERY).matches ? 'dark' : 'light';
  }

  private apply(theme: ThemeMode): void {
    this.document.documentElement.setAttribute(THEME_ATTRIBUTE, theme);
    this.theme.set(theme);
  }
}
