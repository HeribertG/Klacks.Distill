// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AssistantOverlaySide } from './assistant-overlay-side.type';

export interface AssistantOverlayPlacement {
  readonly side: AssistantOverlaySide;
  readonly space: number;
}
