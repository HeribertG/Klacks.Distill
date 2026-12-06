// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const AssistantBarPosition = {
  KEY_STEP_PX: 16,
  PRIMARY_BUTTON: 0,
  RESET_KEY: 'Home',
  BOUNDS_ELEMENT_ID: 'main-content',
  OVERLAY_SPACE_VARIABLE: '--assistant-overlay-space',
} as const;

export const ASSISTANT_BAR_COLLAPSED_MARK = 'collapsed';

export const AssistantBarMoveKeys = {
  ArrowLeft: { x: -1, y: 0 },
  ArrowRight: { x: 1, y: 0 },
  ArrowUp: { x: 0, y: -1 },
  ArrowDown: { x: 0, y: 1 },
} as const;
