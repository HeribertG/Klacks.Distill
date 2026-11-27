// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The two nav icon colours of the active theme, read from color-themes.scss like the sister product's NavIconColorService.
 * Both are computed from the theme signal, so every icon that reads them is painted again after a theme switch.
 * @param standardColor - The standard icon colour (--iconStandartColor)
 * @param selectedColor - The selection colour for the icon of the open page (--iconSelectedColor)
 */
import { computed, DOCUMENT, inject, Injectable } from '@angular/core';
import { ThemeService } from '../../application/preferences/theme.service';
import { ThemeMode } from '../../domain/models/preferences/theme-mode.type';

const STANDARD_COLOR_VARIABLE = '--iconStandartColor';
const SELECTED_COLOR_VARIABLE = '--iconSelectedColor';

@Injectable({ providedIn: 'root' })
export class NavIconColorService {
  private readonly document = inject(DOCUMENT);
  private readonly theme = inject(ThemeService);

  readonly standardColor = computed(() => this.read(STANDARD_COLOR_VARIABLE, this.theme.theme()));
  readonly selectedColor = computed(() => this.read(SELECTED_COLOR_VARIABLE, this.theme.theme()));

  private read(variable: string, _theme: ThemeMode): string {
    const style = this.document.defaultView?.getComputedStyle(this.document.documentElement);
    return style?.getPropertyValue(variable).trim() ?? '';
  }
}
