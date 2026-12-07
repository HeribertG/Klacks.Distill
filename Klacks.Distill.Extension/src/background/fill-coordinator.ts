// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Carries out the two fill triggers. A fill started from Distill is kept as a pending fill in session storage (tab, entry id, exact
 * origin, deadline; never a secret) and decided on every navigation event of that tab: another origin in the top frame drops it, the
 * ready top document of the exact origin is filled once, pinned by its document id. The pending fill is removed before the injection,
 * so nothing is filled twice, and comes back only for the password step after a username-only first step. "Fill this tab" injects once
 * into the top frame of the active tab when an entry has exactly that tab's origin. The secret is loaded right before the injection,
 * only while unlocked, and only when its own login address has the origin being filled. Events are handled one after the other.
 * @param chromeApi - The extension API (injected for tests)
 * @param lock - Tells whether the vault is unlocked
 * @param loadSecret - Decrypts one entry by id, or gives null
 * @param now - The current time in milliseconds (injected for tests)
 */
import type { EntrySecret } from '../crypto/entry-secret.interface.js';
import { fillInPage } from '../fill/fill-in-page.js';
import type { FillMode } from '../fill/fill-mode.type.js';
import type { FillOutcome } from '../fill/fill-outcome.type.js';
import type { FillRequest } from '../fill/fill-request.interface.js';
import { toServiceOrigin } from '../origin/origin-rules.js';
import { FILL_POLL_MS, FILL_WAIT_MS, PENDING_FILL_TIMEOUT_MS } from '../shared/limits.js';
import { SESSION_KEYS } from '../shared/storage-keys.js';
import type { BadgeKind } from './badge-kind.type.js';
import { setBadge } from './badge.js';
import type { LockController } from './lock-controller.js';
import type { NavigationEvent } from './navigation-event.interface.js';
import type { NavigationPhase } from './navigation-phase.type.js';
import { afterFill, decideOnNavigation } from './pending-fill.js';
import type { PendingFillState } from './pending-fill-state.interface.js';
import type { TabFillOutcome } from '../fill/tab-fill-outcome.type.js';

const TOP_FRAME_ID = 0;
const FILL_MODES: readonly FillMode[] = ['full', 'password-only'];
const FILL_OUTCOMES: readonly FillOutcome[] = ['filled', 'username-only', 'no-form', 'refused'];
const BADGE_OF: Readonly<Record<TabFillOutcome, BadgeKind>> = {
  filled: 'filled',
  'username-only': 'filled',
  'no-form': 'refused',
  refused: 'refused',
  locked: 'locked',
};

function isPendingFillState(value: unknown): value is PendingFillState {
  const candidate = value as Partial<PendingFillState> | null;
  return (
    typeof candidate === 'object' &&
    candidate !== null &&
    typeof candidate.tabId === 'number' &&
    typeof candidate.expectedOrigin === 'string' &&
    typeof candidate.entryId === 'string' &&
    typeof candidate.deadline === 'number' &&
    FILL_MODES.some((mode) => mode === candidate.stage)
  );
}

export class FillCoordinator {
  private queue: Promise<void> = Promise.resolve();

  constructor(
    private readonly chromeApi: typeof chrome,
    private readonly lock: LockController,
    private readonly loadSecret: (entryId: string) => Promise<EntrySecret | null>,
    private readonly now: () => number = Date.now,
  ) {}

  listen(): void {
    this.chromeApi.webNavigation.onCommitted.addListener((details) => void this.onNavigation('committed', details));
    this.chromeApi.webNavigation.onDOMContentLoaded.addListener((details) => void this.onNavigation('dom-ready', details));
    this.chromeApi.tabs.onRemoved.addListener((tabId) => void this.onTabRemoved(tabId));
  }

  startPending(tabId: number, entryId: string, expectedOrigin: string): Promise<void> {
    return this.inTurn(() =>
      this.savePending({ tabId, entryId, expectedOrigin, deadline: this.now() + PENDING_FILL_TIMEOUT_MS, stage: 'full' }),
    );
  }

  onNavigation(phase: NavigationPhase, details: Omit<NavigationEvent, 'phase'>): Promise<void> {
    const event: NavigationEvent = {
      phase,
      tabId: details.tabId,
      frameId: details.frameId,
      url: details.url,
      documentId: details.documentId,
    };
    return this.inTurn(() => this.decide(event));
  }

  onTabRemoved(tabId: number): Promise<void> {
    return this.inTurn(async () => {
      if ((await this.loadPending())?.tabId === tabId) await this.clearPending();
    });
  }

  async fillActiveTab(
    tab: Pick<chrome.tabs.Tab, 'id' | 'url'>,
    findEntryByOrigin: (origin: string) => Promise<string | null>,
  ): Promise<TabFillOutcome> {
    const tabId = tab.id;
    if (tabId === undefined) return 'refused';
    const outcome = await this.inTurn(() => this.fillTab(tabId, tab.url, findEntryByOrigin));
    await setBadge(this.chromeApi, tabId, BADGE_OF[outcome]);
    return outcome;
  }

  private inTurn<T>(work: () => Promise<T>): Promise<T> {
    const result = this.queue.then(work);
    this.queue = result.then(
      () => undefined,
      () => undefined,
    );
    return result;
  }

  private async decide(event: NavigationEvent): Promise<void> {
    const pending = await this.loadPending();
    if (pending === null) return;
    const decision = decideOnNavigation(pending, event, this.now());
    if (decision.kind === 'ignore') return;
    await this.clearPending();
    if (decision.kind === 'abort') {
      if (decision.reason === 'origin-mismatch') await setBadge(this.chromeApi, pending.tabId, 'refused');
      return;
    }
    const outcome =
      decision.documentId === ''
        ? 'refused'
        : await this.inject({ tabId: pending.tabId, documentIds: [decision.documentId] }, decision.mode, pending.entryId, pending.expectedOrigin);
    await setBadge(this.chromeApi, pending.tabId, BADGE_OF[outcome]);
    if (outcome === 'locked') return;
    const next = afterFill(pending, outcome, this.now());
    if (next !== null) await this.savePending(next);
  }

  private async fillTab(
    tabId: number,
    url: string | undefined,
    findEntryByOrigin: (origin: string) => Promise<string | null>,
  ): Promise<TabFillOutcome> {
    if ((await this.lock.current()) === null) return 'locked';
    const origin = url === undefined ? null : toServiceOrigin(url);
    if (origin === null) return 'refused';
    let entryId: string | null;
    try {
      entryId = await findEntryByOrigin(origin);
    } catch {
      return 'refused';
    }
    return entryId === null ? 'refused' : this.inject({ tabId, frameIds: [TOP_FRAME_ID] }, 'full', entryId, origin);
  }

  private async inject(
    target: chrome.scripting.InjectionTarget,
    mode: FillMode,
    entryId: string,
    expectedOrigin: string,
  ): Promise<TabFillOutcome> {
    if ((await this.lock.current()) === null) return 'locked';
    let secret: EntrySecret | null;
    try {
      secret = await this.loadSecret(entryId);
    } catch {
      return 'refused';
    }
    if (secret === null || toServiceOrigin(secret.loginUrl) !== expectedOrigin) return 'refused';
    const request: FillRequest = {
      expectedOrigin,
      username: secret.username,
      password: secret.password,
      mode,
      waitMs: FILL_WAIT_MS,
      pollMs: FILL_POLL_MS,
    };
    try {
      const results = await this.chromeApi.scripting.executeScript({ target, func: fillInPage, args: [request] });
      const result: unknown = results[0]?.result;
      return FILL_OUTCOMES.find((known) => known === result) ?? 'no-form';
    } catch {
      return 'no-form';
    }
  }

  private async loadPending(): Promise<PendingFillState | null> {
    const stored = await this.chromeApi.storage.session.get(SESSION_KEYS.pendingFill);
    const value: unknown = stored[SESSION_KEYS.pendingFill];
    return isPendingFillState(value) ? value : null;
  }

  private async savePending(pending: PendingFillState): Promise<void> {
    await this.chromeApi.storage.session.set({ [SESSION_KEYS.pendingFill]: pending });
  }

  private async clearPending(): Promise<void> {
    await this.chromeApi.storage.session.remove(SESSION_KEYS.pendingFill);
  }
}
