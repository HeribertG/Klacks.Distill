// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Carries out the two fill triggers. A tab the extension opened from Distill gets a pending fill in session storage (tab, entry id,
 * login origin and path, the exact site origins of the service, deadline; never a secret), decided on every navigation event of that
 * tab: a top-frame navigation outside the site origins drops it silently; a ready top document on the exact login origin, and for
 * the first fill on the exact path of the stored login address, is first looked at by a dry run that carries no secret, and only when
 * that finds a login form is the secret loaded and injected, pinned to the same document; lock and deadline are checked again right
 * before that injection. The pending fill is removed before any injection and comes back only while no login form was found, or for the
 * password step after a username-only first step, so the secret enters one document at most per step. "Fill this tab" injects once
 * into the top frame of the active tab when an entry has exactly that tab's origin. A secret is injected only while unlocked and only
 * when its own login address has the origin being filled. Events are handled one after the other. "Fill this tab" answers which case
 * happened (filled, no stored login for this site, page not on the stored address, no form, a form that sends elsewhere, injection
 * not allowed, locked) and writes the reason to the service worker console: outcome, origin and the browser's error text, never a
 * user name or a password. For a pending fill a refused injection counts as "no form yet", so the fill keeps waiting.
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
import type { TabFillOutcome } from '../fill/tab-fill-outcome.type.js';
import { toServiceOrigin } from '../origin/origin-rules.js';
import { FILL_POLL_MS, FILL_WAIT_MS, PENDING_FILL_TIMEOUT_MS } from '../shared/limits.js';
import { SESSION_KEYS } from '../shared/storage-keys.js';
import type { BadgeKind } from './badge-kind.type.js';
import { setBadge } from './badge.js';
import type { LockController } from './lock-controller.js';
import type { NavigationEvent } from './navigation-event.interface.js';
import type { NavigationPhase } from './navigation-phase.type.js';
import { logFillReason } from './fill-log.js';
import { afterFill, decideOnNavigation } from './pending-fill.js';
import type { PendingFillState } from './pending-fill-state.interface.js';

const TOP_FRAME_ID = 0;
const NOT_ALLOWED = 'not-allowed';
const NO_SECRET = '';
const FILL_MODES: readonly FillMode[] = ['full', 'password-only'];
const FILL_OUTCOMES: readonly FillOutcome[] = ['filled', 'username-only', 'no-form', 'refused', 'wrong-address'];
const OUTCOMES_WITH_A_FORM: readonly TabFillOutcome[] = ['filled', 'username-only'];
const BADGE_OF: Readonly<Record<TabFillOutcome, BadgeKind>> = {
  filled: 'filled',
  'username-only': 'filled',
  'no-form': 'refused',
  refused: 'refused',
  'wrong-address': 'refused',
  'no-entry': 'refused',
  'not-allowed': 'missing-permission',
  locked: 'locked',
};
const SILENT_AFTER_OPEN: readonly TabFillOutcome[] = ['no-form', 'refused', 'wrong-address'];

function asPendingFillOutcome(outcome: FillOutcome | 'not-allowed'): FillOutcome {
  return outcome === NOT_ALLOWED ? 'no-form' : outcome;
}

function isPendingFillState(value: unknown): value is PendingFillState {
  const candidate = value as Partial<PendingFillState> | null;
  return (
    typeof candidate === 'object' &&
    candidate !== null &&
    typeof candidate.tabId === 'number' &&
    typeof candidate.entryId === 'string' &&
    typeof candidate.loginOrigin === 'string' &&
    typeof candidate.loginPath === 'string' &&
    Array.isArray(candidate.allowedOrigins) &&
    candidate.allowedOrigins.every((origin: unknown) => typeof origin === 'string') &&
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

  startPending(tabId: number, entryId: string, loginUrl: string, siteOrigins: readonly string[]): Promise<void> {
    return this.inTurn(async () => {
      const loginOrigin = toServiceOrigin(loginUrl);
      if (loginOrigin === null || !siteOrigins.includes(loginOrigin)) return;
      await this.savePending({
        tabId,
        entryId,
        loginOrigin,
        loginPath: new URL(loginUrl).pathname,
        allowedOrigins: [...siteOrigins],
        deadline: this.now() + PENDING_FILL_TIMEOUT_MS,
        stage: 'full',
      });
    });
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
    if (tabId === undefined) return 'no-entry';
    const outcome = await this.inTurn(() => this.fillTab(tabId, tab.url, findEntryByOrigin));
    if (outcome !== NOT_ALLOWED) logFillReason(outcome, tab.url === undefined ? null : toServiceOrigin(tab.url));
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
    if (decision.kind === 'abort') return;
    const outcome = await this.fillOpenedTab(pending, decision.documentId, decision.mode);
    if (!SILENT_AFTER_OPEN.includes(outcome)) await setBadge(this.chromeApi, pending.tabId, BADGE_OF[outcome]);
    if (outcome === 'locked') return;
    const next = afterFill(pending, outcome, this.now());
    if (next !== null) await this.savePending(next);
  }

  private async fillOpenedTab(pending: PendingFillState, documentId: string, mode: FillMode): Promise<FillOutcome | 'locked'> {
    if (documentId === '') return 'refused';
    const target: chrome.scripting.InjectionTarget = { tabId: pending.tabId, documentIds: [documentId] };
    const onlyOnPath = mode === 'full' ? pending.loginPath : null;
    const seen = asPendingFillOutcome(await this.inject(target, this.request(pending.loginOrigin, mode, onlyOnPath, null)));
    if (!OUTCOMES_WITH_A_FORM.includes(seen)) return seen;
    const secret = await this.secretFor(pending.entryId, pending.loginOrigin);
    if (typeof secret === 'string') return secret;
    if (this.now() > pending.deadline) return 'refused';
    if ((await this.lock.current()) === null) return 'locked';
    return asPendingFillOutcome(await this.inject(target, this.request(pending.loginOrigin, mode, onlyOnPath, secret)));
  }

  private async fillTab(
    tabId: number,
    url: string | undefined,
    findEntryByOrigin: (origin: string) => Promise<string | null>,
  ): Promise<TabFillOutcome> {
    if ((await this.lock.current()) === null) return 'locked';
    const origin = url === undefined ? null : toServiceOrigin(url);
    if (origin === null) return 'no-entry';
    let entryId: string | null;
    try {
      entryId = await findEntryByOrigin(origin);
    } catch {
      return 'no-entry';
    }
    if (entryId === null) return 'no-entry';
    const secret = await this.secretFor(entryId, origin);
    return typeof secret === 'string' ? secret : this.inject({ tabId, frameIds: [TOP_FRAME_ID] }, this.request(origin, 'full', null, secret));
  }

  private async secretFor(entryId: string, loginOrigin: string): Promise<EntrySecret | 'locked' | 'refused' | 'wrong-address'> {
    if ((await this.lock.current()) === null) return 'locked';
    let secret: EntrySecret | null;
    try {
      secret = await this.loadSecret(entryId);
    } catch {
      return 'refused';
    }
    if (secret === null) return 'refused';
    return toServiceOrigin(secret.loginUrl) === loginOrigin ? secret : 'wrong-address';
  }

  private request(loginOrigin: string, mode: FillMode, onlyOnPath: string | null, secret: EntrySecret | null): FillRequest {
    return {
      expectedOrigin: loginOrigin,
      username: secret?.username ?? NO_SECRET,
      password: secret?.password ?? NO_SECRET,
      mode,
      onlyOnPath,
      dryRun: secret === null,
      waitMs: FILL_WAIT_MS,
      pollMs: FILL_POLL_MS,
    };
  }

  private async inject(target: chrome.scripting.InjectionTarget, request: FillRequest): Promise<FillOutcome | 'not-allowed'> {
    try {
      const results = await this.chromeApi.scripting.executeScript({ target, func: fillInPage, args: [request] });
      const result: unknown = results[0]?.result;
      return FILL_OUTCOMES.find((known) => known === result) ?? 'no-form';
    } catch (error) {
      logFillReason(NOT_ALLOWED, request.expectedOrigin, error instanceof Error ? error.message : String(error));
      return NOT_ALLOWED;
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
