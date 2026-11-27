// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ThemeOption } from '../models/preferences/theme-option.interface';

export const THEME_OPTIONS: readonly ThemeOption[] = [
  { value: 'light', labelKey: 'theme.light' },
  { value: 'klacks', labelKey: 'theme.klacks' },
  { value: 'dark', labelKey: 'theme.dark' },
  { value: 'high-contrast', labelKey: 'theme.high-contrast' },
  { value: 'blue', labelKey: 'theme.blue' },
  { value: 'warm', labelKey: 'theme.warm' },
  { value: 'oled', labelKey: 'theme.oled' },
  { value: 'dimmed', labelKey: 'theme.dimmed' },
];
