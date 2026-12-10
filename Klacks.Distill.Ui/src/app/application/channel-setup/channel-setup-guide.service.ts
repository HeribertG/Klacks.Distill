// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The channel setup guide in the browser. The server holds the list of kinds and the state; this service shows what GET
 * /api/channel-setup answers and walks the open kinds in the server's order. It asks the server whether this client may open the
 * guide by itself (once per installation, plus one comeback at a start after it was closed without an answer; the server decides),
 * but not while the owner is still setting up the AI on the settings page: offerAtStart (the bar appears) asks at once on any other
 * page (before the first navigation has ended it waits for that page), else when the owner leaves the settings page, as a start;
 * every later leaving of the settings page asks again, not as a start. offerAfterAiStep asks at once, also on the settings page,
 * when the AI step may just have been finished there (a default model was chosen, or a model update that may have set one ended),
 * as a start while the start's ask is still pending. A refused ask after either reloads the state quietly, since the AI may have
 * changed.
 * Nothing is asked while the guide is shown. The ticks of the selection live here, not in the bubble, so they survive the bubble
 * being rebuilt (the bar folded and unfolded) and a reload of the state; showing the selection ticks the kinds that are chosen and
 * still open, so choosing again never drops them unseen (a choice replaces the earlier one on the server); choose clears them. openSelection starts it with the selection at any time
 * (button "Kanal mit Hilfe hinzufügen", the welcome of the greeting); continueGuide resumes it (the greeting's reminder); a request
 * of the assistant to open the guide continues at the first open kind, or shows the selection when no kind is open (no write). For the
 * current kind it opens the settings at the accounts and asks the accounts card, through pendingAdd, to open the add dialog of that
 * kind. accountsChanged (the card's account list changed) reloads the state and moves on; the last kind finishes the guide. The end
 * shows no card: when every chosen kind is connected the guide just closes; when a chosen kind is still not connected (skipped, or
 * left open by "Später" or the close icon) it shows the view "later", one line naming those kinds, which the bubble closes at the
 * owner's next click or key. A navigate
 * request of the assistant only opens the dialog of that kind. The service never sees a credential. A failure of a call the owner
 * started sets errorKey and unfolds the assistant bar, so the bubble shows it even while the guide is closed; a new call or close
 * clears it. The automatic offer after a key and the reminder's load fail quietly. A 401 shows no error: the session interceptor
 * already opens the sign-in. A kind in the server's open list that this client does not know is passed over; when only such kinds are open, the guide closes
 * without finishing, so a newer page keeps them.
 * @param overview - The last answer of the server, null before the first
 * @param view - What the bubble at the assistant bar shows
 * @param current - The kind the guide walks now, null when none
 * @param progress - Position of the current kind among the chosen ones
 * @param unconnected - The chosen kinds that are not connected (skipped or still open), named by the view "later"
 * @param pendingAdd - The kind whose add dialog the accounts card shall open, null when none
 * @param picked - The kinds ticked in the selection
 * @param busy - A call runs
 * @param errorKey - Text key of the last failure, null when none
 */
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { filter, Observable } from 'rxjs';
import { CHANNEL_GUIDE_CLOSED_VIEW, CHANNEL_GUIDE_LATER_VIEW, CHANNEL_GUIDE_SELECTION_VIEW, CHANNEL_SETUP_ERROR_KEY } from '../../domain/constants/channel-setup.constants';
import { isSourceKind } from '../../domain/constants/source-kind-list.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { GuidedFirstStep } from '../../domain/models/assistant/guided-first-step.type';
import { ChannelGuideProgress } from '../../domain/models/channel-setup/channel-guide-progress.interface';
import { ChannelGuideView } from '../../domain/models/channel-setup/channel-guide-view.type';
import { ChannelSetupEntry } from '../../domain/models/channel-setup/channel-setup-entry.interface';
import { ChannelSetupOverview } from '../../domain/models/channel-setup/channel-setup-overview.interface';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import { DataChannelSetupService } from '../../infrastructure/api/data-channel-setup.service';
import { AssistantBarCollapseService } from '../assistant/assistant-bar-collapse.service';
import { AssistantTurnService } from '../assistant/assistant-turn.service';
import { FirstStepGuideService } from '../assistant/first-step-guide.service';
import { isSettingsUrl } from '../../domain/helpers/settings-url.helper';
import { statusOf } from '../shared/http-status.helper';

const ACCOUNTS_STEP: GuidedFirstStep = 'ConnectSource';
const FIRST_POSITION = 1;
const SILENT = true;

@Injectable({ providedIn: 'root' })
export class ChannelSetupGuideService {
  private readonly api = inject(DataChannelSetupService);
  private readonly firstSteps = inject(FirstStepGuideService);
  private readonly bar = inject(AssistantBarCollapseService);
  private readonly turns = inject(AssistantTurnService);
  private readonly router = inject(Router);
  private readonly state = signal<ChannelSetupOverview | null>(null);
  private readonly shown = signal<ChannelGuideView>(CHANNEL_GUIDE_CLOSED_VIEW);
  private readonly addRequest = signal<SourceKind | null>(null);
  private readonly running = signal(false);
  private readonly failure = signal<string | null>(null);
  private readonly picks = signal<ReadonlySet<SourceKind>>(new Set<SourceKind>());
  private startPending = false;
  private awaitingFirstPage = false;
  private onSettings = false;

  readonly overview = this.state.asReadonly();
  readonly view = this.shown.asReadonly();
  readonly pendingAdd = this.addRequest.asReadonly();
  readonly busy = this.running.asReadonly();
  readonly errorKey = this.failure.asReadonly();
  readonly picked = this.picks.asReadonly();
  readonly current = computed<SourceKind | null>(() => this.state()?.open.find(isSourceKind) ?? null);
  readonly unconnected = computed<readonly ChannelSetupEntry[]>(
    () => this.state()?.channels.filter((channel) => channel.chosen && !channel.done) ?? [],
  );
  readonly progress = computed<ChannelGuideProgress>(() => {
    const chosen = this.state()?.channels.filter((channel) => channel.chosen) ?? [];
    const handled = chosen.filter((channel) => channel.done || channel.skipped).length;
    return { index: handled + FIRST_POSITION, total: chosen.length };
  });

  constructor() {
    const destroyRef = inject(DestroyRef);
    this.turns.navigations.pipe(takeUntilDestroyed(destroyRef)).subscribe((kind) => this.openKind(kind));
    this.turns.guideOpenings.pipe(takeUntilDestroyed(destroyRef)).subscribe(() => this.openForAssistant());
    this.router.events
      .pipe(
        filter((event): event is NavigationEnd => event instanceof NavigationEnd),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe((event) => this.followPage(event.urlAfterRedirects));
  }

  offerAtStart(): void {
    this.awaitingFirstPage = !this.router.navigated;
    if (!this.awaitingFirstPage) this.startOn(this.router.url);
  }

  openSelection(): void {
    this.reload(() => this.show(CHANNEL_GUIDE_SELECTION_VIEW));
  }

  continueGuide(): void {
    this.reload(() => this.walkOrFinish());
  }

  offerAfterAiStep(): void {
    const atStart = this.startPending;
    this.startPending = false;
    this.offer(atStart, () => this.loadOverview());
  }

  loadOverview(): void {
    this.reload(() => undefined, SILENT);
  }

  togglePick(kind: SourceKind): void {
    const next = new Set(this.picks());
    if (next.has(kind)) next.delete(kind);
    else next.add(kind);
    this.picks.set(next);
  }

  choose(kinds: readonly SourceKind[]): void {
    this.picks.set(new Set<SourceKind>());
    this.call(this.api.choose(kinds), () => this.reload(() => this.walkOrFinish()));
  }

  skipCurrent(): void {
    const kind = this.current();
    if (kind === null) return;
    this.call(this.api.skip(kind), () => this.reload(() => this.walkOrFinish()));
  }

  postpone(): void {
    this.call(this.api.postpone(), () => this.endOrNameTheRest());
  }

  close(): void {
    this.failure.set(null);
    this.shown.set('closed');
  }

  reopenCurrent(): void {
    const kind = this.current();
    if (kind !== null) this.openKind(kind);
  }

  accountsChanged(): void {
    if (this.shown() !== 'channel') return;
    const before = this.current();
    this.reload(() => {
      if (this.current() === before) return;
      this.walkOrFinish();
    });
  }

  takePendingAdd(): SourceKind | null {
    const kind = this.addRequest();
    this.addRequest.set(null);
    return kind;
  }

  private startOn(url: string): void {
    this.onSettings = isSettingsUrl(url);
    this.startPending = this.onSettings;
    if (!this.onSettings) this.offer(true);
  }

  private followPage(url: string): void {
    if (this.awaitingFirstPage) {
      this.awaitingFirstPage = false;
      this.startOn(url);
      return;
    }
    const wasOnSettings = this.onSettings;
    this.onSettings = isSettingsUrl(url);
    if (!wasOnSettings || this.onSettings) return;
    const atStart = this.startPending;
    this.startPending = false;
    this.offer(atStart, () => this.loadOverview());
  }

  private offer(atStart: boolean, whenRefused: () => void = () => undefined): void {
    if (this.shown() !== CHANNEL_GUIDE_CLOSED_VIEW) return;
    this.call(
      this.api.claimAutoOpen(atStart),
      (answer) => {
        if (!answer.claimed || answer.overview === null) {
          whenRefused();
          return;
        }
        this.state.set(answer.overview);
        this.showClaimed();
      },
      SILENT,
    );
  }

  private showClaimed(): void {
    if (this.current() === null) this.show(CHANNEL_GUIDE_SELECTION_VIEW);
    else this.walkOrFinish();
  }

  private openForAssistant(): void {
    this.turns.closeOverlay();
    this.reload(() => this.showClaimed());
  }

  private walkOrFinish(): void {
    if ((this.state()?.open.length ?? 0) === 0) {
      this.call(this.api.finish(), () => this.endOrNameTheRest());
      return;
    }
    if (this.current() === null) {
      this.close();
      return;
    }
    this.show('channel');
    this.reopenCurrent();
  }

  private endOrNameTheRest(): void {
    if (this.unconnected().length > 0) this.show(CHANNEL_GUIDE_LATER_VIEW);
    else this.shown.set(CHANNEL_GUIDE_CLOSED_VIEW);
  }

  private openKind(kind: SourceKind): void {
    this.turns.closeOverlay();
    this.firstSteps.lead(ACCOUNTS_STEP);
    this.addRequest.set(kind);
  }

  private show(view: ChannelGuideView): void {
    if (view === CHANNEL_GUIDE_SELECTION_VIEW) this.picks.set(new Set(this.state()?.open.filter(isSourceKind) ?? []));
    this.failure.set(null);
    this.shown.set(view);
    this.bar.expand();
  }

  private reload(then: () => void, silent = false): void {
    this.call(
      this.api.overview(),
      (overview) => {
        this.state.set(overview);
        then();
      },
      silent,
    );
  }

  private call<T>(request: Observable<T>, then: (value: T) => void, silent = false): void {
    this.running.set(true);
    if (!silent) this.failure.set(null);
    request.subscribe({
      next: (value) => {
        this.running.set(false);
        then(value);
      },
      error: (error: unknown) => {
        this.running.set(false);
        if (silent || statusOf(error) === HttpStatus.UNAUTHORIZED) return;
        this.failure.set(CHANNEL_SETUP_ERROR_KEY);
        this.bar.expand();
      },
    });
  }
}
