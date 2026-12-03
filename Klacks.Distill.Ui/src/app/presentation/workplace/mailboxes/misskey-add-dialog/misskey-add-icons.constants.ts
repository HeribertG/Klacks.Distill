// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faArrowsRotate, faRotateRight } from '@fortawesome/free-solid-svg-icons';

export const MISSKEY_ADD_LINK_ICON_SIZE = 18;

export const MISSKEY_ADD_ICONS = {
  retry: faRotateRight,
  restart: faArrowsRotate,
} as const;
