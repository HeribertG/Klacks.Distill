// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const AssistantBarPosition = {
  KEY_STEP_PX: 16,
  TOP_INSET_PX: 65,
  BOTTOM_INSET_PX: 24,
  SIDE_INSET_PX: 0,
  PRIMARY_BUTTON: 0,
  RESET_KEY: 'Home',
} as const;

export const AssistantBarMoveKeys = {
  ArrowLeft: { x: -1, y: 0 },
  ArrowRight: { x: 1, y: 0 },
  ArrowUp: { x: 0, y: -1 },
  ArrowDown: { x: 0, y: 1 },
} as const;
