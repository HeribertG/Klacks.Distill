// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The decisions of a pending fill, as pure functions. The pending fill belongs to one tab that the extension opened on a site of the
 * service. A navigation of another tab or of a subframe is ignored. A navigation of the tab's top frame after the deadline, or to any
 * origin outside the exact site origins of the entry, aborts the fill. Inside the set the fill waits; only a ready top document on the
 * exact login origin is tried, pinned to that document, and the first fill only on the exact path of the stored login address: the
 * link that was opened comes from a note, so its path is not trusted to be a login page. Only the password step that follows a
 * username-only first step may be on another path of the login origin. After a fill or a refusal the pending fill ends; a page without a login form
 * leaves it waiting until the deadline; a username-only first step waits once more for the password step of the same login.
 * @param pending - The pending fill of one tab (no secrets)
 * @param event - A navigation event of any tab and frame
 * @param outcome - What the in-page fill reported
 * @param now - The current time in milliseconds
 */
import type { FillOutcome } from '../fill/fill-outcome.type.js';
import { toServiceOrigin } from '../origin/origin-rules.js';
import { PENDING_FILL_TIMEOUT_MS } from '../shared/limits.js';
import type { FillDecision } from './fill-decision.type.js';
import type { NavigationEvent } from './navigation-event.interface.js';
import type { PendingFillState } from './pending-fill-state.interface.js';

const TOP_FRAME_ID = 0;

export function decideOnNavigation(pending: PendingFillState, event: NavigationEvent, now: number): FillDecision {
  if (event.tabId !== pending.tabId || event.frameId !== TOP_FRAME_ID) return { kind: 'ignore' };
  if (now > pending.deadline) return { kind: 'abort', reason: 'timeout' };
  const origin = toServiceOrigin(event.url);
  if (origin === null || !pending.allowedOrigins.includes(origin)) return { kind: 'abort', reason: 'origin-mismatch' };
  if (event.phase === 'committed' || origin !== pending.loginOrigin) return { kind: 'ignore' };
  if (pending.stage === 'full' && new URL(event.url).pathname !== pending.loginPath) return { kind: 'ignore' };
  return { kind: 'fill', documentId: event.documentId, mode: pending.stage };
}

export function afterFill(pending: PendingFillState, outcome: FillOutcome, now: number): PendingFillState | null {
  if (outcome === 'no-form') return pending;
  if (outcome === 'username-only' && pending.stage === 'full') {
    return { ...pending, stage: 'password-only', deadline: now + PENDING_FILL_TIMEOUT_MS };
  }
  return null;
}
