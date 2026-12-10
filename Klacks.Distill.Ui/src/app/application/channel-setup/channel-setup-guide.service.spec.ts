// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Event, NavigationEnd, Router } from '@angular/router';
import { Observable, of, Subject, throwError } from 'rxjs';
import { ChannelSetupAutoOpenAnswer } from '../../domain/models/channel-setup/channel-setup-auto-open-answer.interface';
import { ChannelSetupOverview } from '../../domain/models/channel-setup/channel-setup-overview.interface';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import { DataChannelSetupService } from '../../infrastructure/api/data-channel-setup.service';
import { channelSetupEntryOf, channelSetupOverviewOf } from '../../testing/channel-setup.testing';
import { AssistantBarCollapseService } from '../assistant/assistant-bar-collapse.service';
import { AssistantTurnService } from '../assistant/assistant-turn.service';
import { FirstStepGuideService } from '../assistant/first-step-guide.service';
import { ChannelSetupGuideService } from './channel-setup-guide.service';

const SERVER_ERROR = 500;
const UNAUTHORIZED = 401;
const serverError = (): Observable<never> => throwError(() => new HttpErrorResponse({ status: SERVER_ERROR }));

describe('ChannelSetupGuideService', () => {
  let guide: ChannelSetupGuideService;
  let overviews: ChannelSetupOverview[];
  let claimAnswer: ChannelSetupAutoOpenAnswer;
  let chooseAnswer: () => Observable<void>;
  let overviewFails: boolean;
  let claimFails: boolean;
  let calls: string[];
  let lead: ReturnType<typeof vi.fn>;
  let expand: ReturnType<typeof vi.fn>;
  let closeOverlay: ReturnType<typeof vi.fn>;
  let navigations: Subject<SourceKind>;
  let guideOpenings: Subject<void>;
  let routerEvents: Subject<Event>;
  let router: { url: string; navigated: boolean; events: Subject<Event> };
  let navigationId: number;

  const writes = (): string[] => calls.filter((call) => call !== 'overview');
  const overviewCalls = (): number => calls.filter((call) => call === 'overview').length;
  const walking = (open: SourceKind[]): ChannelSetupOverview => channelSetupOverviewOf({ state: 'Guiding', open });

  beforeEach(() => {
    overviews = [];
    claimAnswer = { claimed: false, overview: null };
    chooseAnswer = () => of(undefined);
    overviewFails = false;
    claimFails = false;
    calls = [];
    lead = vi.fn();
    expand = vi.fn();
    closeOverlay = vi.fn();
    navigations = new Subject<SourceKind>();
    guideOpenings = new Subject<void>();
    routerEvents = new Subject<Event>();
    router = { url: '/dashboard', navigated: true, events: routerEvents };
    navigationId = 0;
    TestBed.configureTestingModule({
      providers: [
        {
          provide: DataChannelSetupService,
          useValue: {
            overview: () => {
              calls.push('overview');
              return overviewFails ? serverError() : of(overviews.shift() ?? channelSetupOverviewOf());
            },
            claimAutoOpen: (atStart: boolean) => {
              calls.push(`claim:${atStart}`);
              return claimFails ? serverError() : of(claimAnswer);
            },
            choose: (kinds: readonly SourceKind[]) => {
              calls.push(`choose:${kinds.join(',')}`);
              return chooseAnswer();
            },
            skip: (kind: SourceKind) => {
              calls.push(`skip:${kind}`);
              return of(undefined);
            },
            postpone: () => {
              calls.push('postpone');
              return of(undefined);
            },
            finish: () => {
              calls.push('finish');
              return of(undefined);
            },
          },
        },
        { provide: FirstStepGuideService, useValue: { lead } },
        { provide: AssistantBarCollapseService, useValue: { expand } },
        { provide: AssistantTurnService, useValue: { navigations, guideOpenings, closeOverlay } },
        { provide: Router, useValue: router },
      ],
    });
    guide = TestBed.inject(ChannelSetupGuideService);
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  const navigateTo = (url: string): void => {
    router.url = url;
    navigationId += 1;
    routerEvents.next(new NavigationEnd(navigationId, url, url));
  };

  const startWalking = (): void => {
    overviews.push(walking(['Telegram', 'Mastodon']));
    guide.choose(['Telegram', 'Mastodon']);
  };

  it('at a start on another page it asks the server at once and opens only when the server lets this client claim it', () => {
    guide.offerAtStart();

    expect(calls).toEqual(['claim:true']);
    expect(guide.view()).toBe('closed');
    expect(expand).not.toHaveBeenCalled();

    claimAnswer = { claimed: true, overview: channelSetupOverviewOf({ state: 'Choosing' }) };
    guide.offerAtStart();

    expect(guide.view()).toBe('selection');
    expect(expand).toHaveBeenCalledTimes(1);
    expect(guide.overview()?.state).toBe('Choosing');
  });

  it('at a start on the settings page it waits and asks as a start once the owner leaves that page', () => {
    router.url = '/settings#ai';
    claimAnswer = { claimed: true, overview: channelSetupOverviewOf({ state: 'Choosing' }) };

    guide.offerAtStart();
    navigateTo('/settings#accounts');

    expect(calls).toEqual([]);
    expect(guide.view()).toBe('closed');

    navigateTo('/notes');

    expect(calls).toEqual(['claim:true']);
    expect(guide.view()).toBe('selection');
  });

  it('a start before the first navigation has ended waits for that page and asks nothing while it is the settings page', () => {
    router.url = '/';
    router.navigated = false;

    guide.offerAtStart();
    navigateTo('/settings#ai');

    expect(calls).toEqual([]);

    navigateTo('/notes');

    expect(calls).toEqual(['claim:true', 'overview']);
  });

  it('a later start on another page clears a start that waited on the settings page', () => {
    router.url = '/settings';
    guide.offerAtStart();
    router.url = '/notes';
    guide.offerAtStart();
    navigateTo('/settings');
    navigateTo('/dashboard');

    expect(calls).toEqual(['claim:true', 'claim:false', 'overview']);
  });

  it('a refused ask after leaving the settings page reloads the state quietly, so a model set there is known', () => {
    guide.offerAtStart();
    navigateTo('/settings');
    overviews.push(channelSetupOverviewOf({ aiReady: true }));
    navigateTo('/notes');

    expect(guide.overview()?.aiReady).toBe(true);
    expect(guide.view()).toBe('closed');
    expect(guide.errorKey()).toBeNull();
  });

  it('leaving the settings page later asks without the start, and moving between other pages asks nothing', () => {
    guide.offerAtStart();
    navigateTo('/notes');
    navigateTo('/dashboard');

    expect(calls).toEqual(['claim:true']);

    navigateTo('/settings');
    navigateTo('/notes');

    expect(calls).toEqual(['claim:true', 'claim:false', 'overview']);
  });

  it('once the AI step is done on the settings page it asks at once as the start that waited there', () => {
    router.url = '/settings#ai';
    claimAnswer = { claimed: true, overview: channelSetupOverviewOf({ state: 'Choosing' }) };
    guide.offerAtStart();

    guide.offerAfterAiStep();

    expect(calls).toEqual(['claim:true']);
    expect(guide.view()).toBe('selection');
    expect(expand).toHaveBeenCalledTimes(1);
  });

  it('a refused ask after the AI step reloads the state quietly and the next one is no longer a start', () => {
    router.url = '/settings#ai';
    guide.offerAtStart();
    overviews.push(channelSetupOverviewOf({ aiReady: true }));

    guide.offerAfterAiStep();
    guide.offerAfterAiStep();

    expect(calls).toEqual(['claim:true', 'overview', 'claim:false', 'overview']);
    expect(guide.overview()?.aiReady).toBe(true);
    expect(guide.view()).toBe('closed');
    expect(guide.errorKey()).toBeNull();
  });

  it('the selection ticks the chosen kinds that are still open, so choosing again does not drop them unseen', () => {
    overviews.push(channelSetupOverviewOf({ state: 'Postponed', open: ['Telegram'] }));

    guide.openSelection();

    expect(guide.view()).toBe('selection');
    expect([...guide.picked()]).toEqual(['Telegram']);
  });

  it('keeps the ticks across a reload of the state and clears them when the kinds are chosen', () => {
    guide.openSelection();
    guide.togglePick('Imap');
    guide.togglePick('Telegram');
    guide.togglePick('Imap');

    guide.loadOverview();

    expect([...guide.picked()]).toEqual(['Telegram']);

    overviews.push(walking(['Telegram']));
    guide.choose(['Telegram']);

    expect(guide.picked().size).toBe(0);
  });

  it('asks nothing after the AI step while the guide is already shown', () => {
    guide.openSelection();
    guide.offerAfterAiStep();

    expect(calls).toEqual(['overview']);
  });

  it('asks nothing while the guide is already shown', () => {
    guide.openSelection();
    navigateTo('/settings');
    navigateTo('/notes');

    expect(calls).toEqual(['overview']);
  });

  it('the assistant opens the selection when no kind is open, without a write', () => {
    guideOpenings.next();

    expect(guide.view()).toBe('selection');
    expect(writes()).toEqual([]);
    expect(closeOverlay).toHaveBeenCalledTimes(1);
  });

  it('the assistant continues the guide at its first open kind', () => {
    overviews.push(walking(['Mastodon']));

    guideOpenings.next();

    expect(guide.view()).toBe('channel');
    expect(guide.current()).toBe('Mastodon');
    expect(guide.pendingAdd()).toBe('Mastodon');
    expect(writes()).toEqual([]);
  });

  it('choosing starts with the first open kind and opens its add dialog', () => {
    startWalking();

    expect(calls).toEqual(['choose:Telegram,Mastodon', 'overview']);
    expect(guide.view()).toBe('channel');
    expect(guide.current()).toBe('Telegram');
    expect(lead).toHaveBeenCalledWith('ConnectSource');
    expect(guide.pendingAdd()).toBe('Telegram');
  });

  it('the progress counts handled kinds of the chosen ones', () => {
    overviews.push(
      channelSetupOverviewOf({
        state: 'Guiding',
        channels: [
          channelSetupEntryOf({ chosen: true, done: true }),
          channelSetupEntryOf({ kind: 'Telegram', nameKey: 'account-kind.telegram', chosen: true }),
          channelSetupEntryOf({ kind: 'Mastodon', nameKey: 'account-kind.mastodon', chosen: true }),
          channelSetupEntryOf({ kind: 'Slack', nameKey: 'account-kind.slack' }),
        ],
        open: ['Telegram', 'Mastodon'],
      }),
    );

    guide.continueGuide();

    expect(guide.progress()).toEqual({ index: 2, total: 3 });
  });

  it('a saved account moves on to the next kind and the last one finishes the guide', () => {
    startWalking();
    expect(guide.takePendingAdd()).toBe('Telegram');

    overviews.push(walking(['Mastodon']));
    guide.accountsChanged();

    expect(guide.current()).toBe('Mastodon');
    expect(guide.pendingAdd()).toBe('Mastodon');
    expect(guide.view()).toBe('channel');

    overviews.push(walking([]));
    guide.accountsChanged();

    expect(calls[calls.length - 1]).toBe('finish');
    expect(guide.view()).toBe('closed');
  });

  it('the end shows the line "later" when a chosen kind was skipped, naming the chosen kinds that are not connected', () => {
    startWalking();
    const skipped = channelSetupEntryOf({ kind: 'Telegram', nameKey: 'account-kind.telegram', chosen: true, skipped: true });
    overviews.push({ ...walking([]), channels: [channelSetupEntryOf({ chosen: true, done: true }), skipped] });
    expand.mockClear();

    guide.skipCurrent();

    expect(calls[calls.length - 1]).toBe('finish');
    expect(guide.view()).toBe('later');
    expect(guide.unconnected().map((channel) => channel.kind)).toEqual(['Telegram']);
    expect(expand).toHaveBeenCalled();
  });

  it('later with chosen kinds still open shows the line "later" that names them', () => {
    overviews.push({
      ...walking(['Telegram']),
      channels: [channelSetupEntryOf({ chosen: true, done: true }), channelSetupEntryOf({ kind: 'Telegram', chosen: true })],
    });
    guide.choose(['Imap', 'Telegram']);

    guide.postpone();

    expect(guide.view()).toBe('later');
    expect(guide.unconnected().map((channel) => channel.kind)).toEqual(['Telegram']);
  });

  it('the current kind skips a kind the client does not know, and is none when only such kinds are open', () => {
    const unknownKind = 'Fax' as unknown as SourceKind;
    overviews.push(walking([unknownKind, 'Mastodon']));
    guide.loadOverview();
    expect(guide.current()).toBe('Mastodon');

    overviews.push(walking([unknownKind]));
    guide.loadOverview();
    expect(guide.current()).toBeNull();
  });

  it('continuing with only kinds the client does not know closes without finishing the guide', () => {
    const unknownKind = 'Fax' as unknown as SourceKind;
    overviews.push(walking([unknownKind]));

    guide.continueGuide();

    expect(calls).not.toContain('finish');
    expect(guide.view()).toBe('closed');
  });

  it('accountsChanged does nothing while the guide is not walking a kind', () => {
    guide.accountsChanged();

    expect(guide.view()).toBe('closed');
    expect(overviewCalls()).toBe(0);
  });

  it('skip posts the current kind and moves on', () => {
    startWalking();
    overviews.push(walking(['Mastodon']));

    guide.skipCurrent();

    expect(writes()).toEqual(['choose:Telegram,Mastodon', 'skip:Telegram']);
    expect(guide.current()).toBe('Mastodon');
    expect(guide.pendingAdd()).toBe('Mastodon');
  });

  it('later postpones and closes', () => {
    startWalking();

    guide.postpone();

    expect(writes()).toEqual(['choose:Telegram,Mastodon', 'postpone']);
    expect(guide.view()).toBe('closed');
  });

  it('a navigate request of the assistant opens that kind\'s dialog without changing the guide', () => {
    navigations.next('Slack');

    expect(lead).toHaveBeenCalledWith('ConnectSource');
    expect(guide.pendingAdd()).toBe('Slack');
    expect(calls).toEqual([]);
    expect(closeOverlay).toHaveBeenCalledTimes(1);
    expect(guide.view()).toBe('closed');
  });

  it('takePendingAdd hands the kind out once', () => {
    startWalking();

    expect(guide.takePendingAdd()).toBe('Telegram');
    expect(guide.takePendingAdd()).toBeNull();
  });

  it('a failed call keeps the view and shows the error', () => {
    guide.openSelection();
    chooseAnswer = () => throwError(() => new HttpErrorResponse({ status: SERVER_ERROR }));

    guide.choose(['Telegram']);

    expect(guide.errorKey()).toBe('channel-setup.error');
    expect(guide.view()).toBe('selection');
    expect(guide.busy()).toBe(false);
  });

  it('an ended session shows no error, because the session interceptor opens the sign-in', () => {
    guide.openSelection();
    chooseAnswer = () => throwError(() => new HttpErrorResponse({ status: UNAUTHORIZED }));

    guide.choose(['Telegram']);

    expect(guide.errorKey()).toBeNull();
    expect(guide.busy()).toBe(false);
  });

  it('a failure of a call the owner started while the guide is closed unfolds the bar for its error, and close clears it', () => {
    overviewFails = true;

    guide.openSelection();

    expect(guide.view()).toBe('closed');
    expect(guide.errorKey()).toBe('channel-setup.error');
    expect(expand).toHaveBeenCalledTimes(1);

    guide.close();

    expect(guide.errorKey()).toBeNull();
  });

  it('a new call clears the error of the last one', () => {
    guide.openSelection();
    chooseAnswer = () => serverError();
    guide.choose(['Telegram']);
    expect(guide.errorKey()).toBe('channel-setup.error');

    guide.postpone();

    expect(guide.errorKey()).toBeNull();
    expect(guide.view()).toBe('closed');
  });

  it('the automatic offer and the load of the reminder fail quietly', () => {
    claimFails = true;
    overviewFails = true;

    guide.offerAtStart();
    guide.loadOverview();

    expect(guide.errorKey()).toBeNull();
    expect(expand).not.toHaveBeenCalled();
    expect(guide.busy()).toBe(false);
  });
});
