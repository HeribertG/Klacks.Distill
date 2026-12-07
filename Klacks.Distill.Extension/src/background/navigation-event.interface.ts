// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { NavigationPhase } from './navigation-phase.type.js';

export interface NavigationEvent {
  phase: NavigationPhase;
  tabId: number;
  frameId: number;
  url: string;
  documentId: string;
}
