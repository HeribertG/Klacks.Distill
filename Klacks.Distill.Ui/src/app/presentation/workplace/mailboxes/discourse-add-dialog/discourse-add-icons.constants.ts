// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faArrowsRotate, faCheck, faCopy, faRotateRight } from '@fortawesome/free-solid-svg-icons';

export const DISCOURSE_ADD_LINK_ICON_SIZE = 18;

export const DISCOURSE_ADD_ICONS = {
  copy: faCopy,
  copied: faCheck,
  retry: faRotateRight,
  restart: faArrowsRotate,
} as const;
