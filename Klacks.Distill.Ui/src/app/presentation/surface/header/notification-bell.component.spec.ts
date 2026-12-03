// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { WAIT } from '../../../application/polling/wait.token';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { OwnerNotificationOverview } from '../../../domain/models/owner-notifications/owner-notification-overview.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { ownerNotificationOverviewOf } from '../../../testing/owner-notifications.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { NotificationBellComponent } from './notification-bell.component';

const OPEN_URL = '/api/owner-notifications/open';
const DUE = '2026-12-03T08:00:00Z';

const group = (kind: 'DeadlineSoon' | 'SignInLost' | 'BudgetUsedUp' | 'FetchFailing', count: number) => ({ kind, count, firstDueUtc: DUE, reported: false });

describe('NotificationBellComponent', () => {
  let fixture: ComponentFixture<NotificationBellComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (overview: OwnerNotificationOverview | null): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [NotificationBellComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        englishTranslation(),
        { provide: WAIT, useValue: new ManualWait().wait },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    if (overview !== null) {
      TestBed.inject(OwnerNotificationOverviewService).start();
      http.expectOne(OPEN_URL).flush(overview);
    }
    fixture = TestBed.createComponent(NotificationBellComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const button = (): HTMLButtonElement => host.querySelector('#header-notifications') as HTMLButtonElement;
  const panel = (): HTMLElement | null => host.querySelector('#header-notifications-panel');
  const badge = (): HTMLElement | null => host.querySelector('#header-notifications-badge');
  const open = async (): Promise<void> => {
    button().click();
    await settle(fixture);
  };

  afterEach(() => {
    http.verify({ ignoreCancelled: true });
    TestBed.resetTestingModule();
  });

  describe('the icon', () => {
    it('is an icon command with a tooltip and no text, closed at first', async () => {
      await create(ownerNotificationOverviewOf());

      expect(button().getAttribute('title')).toBe('Notifications');
      expect(button().getAttribute('aria-label')).toBe('Notifications');
      expect(button().getAttribute('aria-expanded')).toBe('false');
      expect(button().querySelector('svg')?.getAttribute('aria-hidden')).toBe('true');
      expect(textOf(button())).toBe('');
      expect(panel()).toBeNull();
    });

    it('has no badge when nothing is open', async () => {
      await create(ownerNotificationOverviewOf());

      expect(badge()).toBeNull();
      expect(button().classList.contains('tone-attention')).toBe(false);
    });

    it('shows no badge and no error before the first answer', async () => {
      await create(null);

      expect(badge()).toBeNull();
    });

    it('sums the counts of all kinds into the badge, hot and named for screen readers', async () => {
      await create(ownerNotificationOverviewOf({ groups: [group('DeadlineSoon', 2), group('SignInLost', 1), group('BudgetUsedUp', 1)] }));

      expect(textOf(badge())).toBe('4');
      expect(button().classList.contains('tone-attention')).toBe(true);
      expect(button().classList.contains('bell-problem')).toBe(false);
      expect(button().getAttribute('aria-label')).toBe('Notifications, 4 open');
    });

    it('caps a large sum', async () => {
      await create(ownerNotificationOverviewOf({ groups: [group('DeadlineSoon', 120)] }));

      expect(textOf(badge())).toBe('99+');
    });

    it.each(['TokenRejected', 'RecipientUnreachable'] as const)('is red when the channel is %s', async (channelState) => {
      await create(ownerNotificationOverviewOf({ channelState, groups: [group('DeadlineSoon', 1)] }));

      expect(button().classList.contains('bell-problem')).toBe(true);
      expect(button().classList.contains('tone-attention')).toBe(false);
    });
  });

  describe('the list', () => {
    it('says that nothing is urgent', async () => {
      await create(ownerNotificationOverviewOf());

      await open();

      expect(button().getAttribute('aria-expanded')).toBe('true');
      expect(textOf(host.querySelector('#header-notifications-empty'))).toBe('Nothing urgent.');
    });

    it('has one line per kind in the order of the messages, with the count and no name', async () => {
      await create(ownerNotificationOverviewOf({ groups: [group('BudgetUsedUp', 1), group('FetchFailing', 3), group('DeadlineSoon', 2), group('SignInLost', 1)] }));

      await open();

      expect(Array.from(host.querySelectorAll('.bell-link')).map((link) => textOf(link))).toEqual([
        'Notes with a deadline today or tomorrow: 2',
        'Accounts that need a new sign-in: 1',
        'Fetches failing for hours: 3',
        "Today's AI budget is used up.",
      ]);
    });

    it('links each line to the page where it is fixed', async () => {
      await create(ownerNotificationOverviewOf({ groups: [group('DeadlineSoon', 1), group('SignInLost', 1), group('FetchFailing', 1), group('BudgetUsedUp', 1)] }));

      await open();

      expect(Array.from(host.querySelectorAll('.bell-link')).map((link) => link.getAttribute('href'))).toEqual([
        '/notes',
        '/settings#accounts',
        '/settings#accounts',
        '/settings#ai',
      ]);
      expect(host.querySelector('#header-notifications-settings')?.getAttribute('href')).toBe('/settings#notifications');
    });

    it('leaves out a group without a count and a kind it does not know', async () => {
      await create(ownerNotificationOverviewOf({ groups: [group('SignInLost', 0), { ...group('DeadlineSoon', 1), kind: 'Other' as 'DeadlineSoon' }] }));

      await open();

      expect(host.querySelectorAll('.bell-link').length).toBe(0);
      expect(textOf(host.querySelector('#header-notifications-empty'))).toBe('Nothing urgent.');
    });

    it('closes with Escape, with a click outside and with a click on a line', async () => {
      await create(ownerNotificationOverviewOf({ groups: [group('DeadlineSoon', 1)] }));
      const router = TestBed.inject(Router);
      vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

      await open();
      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
      await settle(fixture);
      expect(panel()).toBeNull();

      await open();
      document.body.click();
      await settle(fixture);
      expect(panel()).toBeNull();

      await open();
      panel()?.click();
      await settle(fixture);
      expect(panel()).not.toBeNull();

      (host.querySelector('.bell-link') as HTMLElement).click();
      await settle(fixture);
      expect(panel()).toBeNull();
    });

    it('toggles with the icon', async () => {
      await create(ownerNotificationOverviewOf());

      await open();
      await open();

      expect(panel()).toBeNull();
    });
  });

  describe('the line about Telegram', () => {
    const channel = (): string => textOf(host.querySelector('#header-notifications-channel'));

    it.each([
      [ownerNotificationOverviewOf({ telegramConfigured: false, channelState: 'NotConfigured' }), 'Telegram is not set up.'],
      [ownerNotificationOverviewOf(), 'Telegram is ready.'],
      [ownerNotificationOverviewOf({ quietNow: true }), 'Quiet hours: Telegram messages arrive together in the morning.'],
      [
        ownerNotificationOverviewOf({ channelState: 'TokenRejected' }),
        'Telegram refused the bot token. Nothing is sent until you save a new token.',
      ],
      [
        ownerNotificationOverviewOf({ channelState: 'RecipientUnreachable' }),
        'Telegram cannot reach your chat (bot blocked or chat never started). Nothing is sent until you connect again.',
      ],
    ])('says it for %#', async (overview, text) => {
      await create(overview);

      await open();

      expect(channel()).toBe(text);
    });

    it('names the time of the next message', async () => {
      await create(ownerNotificationOverviewOf({ nextAllowedUtc: '2026-12-03T10:00:00Z' }));

      await open();

      expect(channel()).toMatch(/^The next Telegram message comes at .+ at the earliest\.$/);
    });
  });
});
