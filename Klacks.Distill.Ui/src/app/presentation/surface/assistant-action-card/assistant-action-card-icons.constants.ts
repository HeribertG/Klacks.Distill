// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faRotateLeft, faXmark } from '@fortawesome/free-solid-svg-icons';

export const ASSISTANT_ACTION_CARD_ICONS = {
  confirm: faCheck,
  cancel: faXmark,
  undo: faRotateLeft,
} as const;
