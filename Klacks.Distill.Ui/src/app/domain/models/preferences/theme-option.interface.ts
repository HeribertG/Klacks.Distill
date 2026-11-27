// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ThemeMode } from './theme-mode.type';

export interface ThemeOption {
  readonly value: ThemeMode;
  readonly labelKey: string;
}
