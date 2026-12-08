// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faAnglesDown, faAnglesUp } from '@fortawesome/free-solid-svg-icons';

export const SETTINGS_COMMAND_ICONS = {
  expandAll: faAnglesDown,
  collapseAll: faAnglesUp,
} as const;
