// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The decisions of a pending fill, as pure functions: a navigation of another tab or of a subframe is ignored; a navigation of the
 * tab's top frame to any origin other than the exact stored one, or after the deadline, aborts the fill; the top frame being ready on
 * the exact origin fills once in that document. After a fill the pending state ends, except that a username-only first step waits once
 * more for the password step of the same login.
 * @param pending - The pending fill of one tab (no secrets)
 * @param event - A navigation event of any tab and frame
 * @param outcome - What the in-page fill reported
 * @param now - The current time in milliseconds
 */
import type { FillOutcome } from '../fill/fill-outcome.type.js';
import { isExactOrigin } from '../origin/origin-rules.js';
import { PENDING_FILL_TIMEOUT_MS } from '../shared/limits.js';
import type { FillDecision } from './fill-decision.type.js';
import type { NavigationEvent } from './navigation-event.interface.js';
import type { PendingFillState } from './pending-fill-state.interface.js';

const TOP_FRAME_ID = 0;

export function decideOnNavigation(pending: PendingFillState, event: NavigationEvent, now: number): FillDecision {
  if (event.tabId !== pending.tabId || event.frameId !== TOP_FRAME_ID) return { kind: 'ignore' };
  if (now > pending.deadline) return { kind: 'abort', reason: 'timeout' };
  if (!isExactOrigin(event.url, pending.expectedOrigin)) return { kind: 'abort', reason: 'origin-mismatch' };
  if (event.phase === 'committed') return { kind: 'ignore' };
  return { kind: 'fill', documentId: event.documentId, mode: pending.stage };
}

export function afterFill(pending: PendingFillState, outcome: FillOutcome, now: number): PendingFillState | null {
  if (outcome === 'username-only' && pending.stage === 'full') {
    return { ...pending, stage: 'password-only', deadline: now + PENDING_FILL_TIMEOUT_MS };
  }
  return null;
}
