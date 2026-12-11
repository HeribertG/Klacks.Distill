// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile "Security: sign-ins" of the profile page: the sign-in log, newest first and page by page (sign-ins, the first setup,
 * password changes, sign-outs, locks after wrong passwords and a reset on the server), each row with its time, address, device type
 * and browser; the steps of this browser marked, failed steps and locks set apart. Read only: the log cannot be changed here. The
 * tile provides the page service, so the data ends with it. When the notification overview of the bell says that a security alert
 * would not reach the owner (no working bot and chat), the tile warns that security alerts need a recipient and links to the section "Benachrichtigungen" of the settings, where the bot and the chat are set up.
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnInit } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { OwnerNotificationOverviewService } from '../../../../application/owner-notifications/owner-notification-overview.service';
import { LanguageService } from '../../../../application/preferences/language.service';
import { SignInEventsPageService } from '../../../../application/session/sign-in-events-page.service';
import {
  OWNER_DEVICE_BROWSER_FALLBACK_KEY,
  OWNER_DEVICE_BROWSER_KEYS,
  OWNER_DEVICE_PLATFORM_FALLBACK_KEY,
  OWNER_DEVICE_PLATFORM_KEYS,
} from '../../../../domain/constants/owner-device-keys.constants';
import {
  SIGN_IN_EVENT_ANNOUNCED,
  SIGN_IN_EVENT_FAILED,
  SIGN_IN_EVENT_KIND_FALLBACK_KEY,
  SIGN_IN_EVENT_KIND_KEYS,
  SIGN_IN_EVENT_LOCK_KINDS,
  SIGN_IN_EVENT_METHOD_KEYS,
  SIGN_IN_EVENT_OUTCOME_KEYS,
  SIGN_IN_EVENT_OUTCOME_KINDS,
  SIGN_IN_EVENT_REMINDER,
} from '../../../../domain/constants/sign-in-event-keys.constants';
import { AppPaths, SETTINGS_NOTIFICATIONS_FRAGMENT } from '../../../../domain/constants/app-paths.constants';
import { SIGN_IN_EVENTS_PAGE_LINKS } from '../../../../domain/constants/paging.constants';
import { formatShortTimestamp } from '../../../../domain/helpers/date-format.helper';
import { SignInEvent } from '../../../../domain/models/session/sign-in-event.interface';
import { SimplePaginationComponent } from '../../../shared/simple-pagination/simple-pagination.component';
import { ExplainButtonComponent } from '../../../shared/explain-button/explain-button.component';

@Component({
  selector: 'app-profile-sign-ins',
  imports: [ExplainButtonComponent, TranslateModule, RouterLink, SimplePaginationComponent],
  providers: [SignInEventsPageService],
  templateUrl: './profile-sign-ins.component.html',
  styleUrl: './profile-sign-ins.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileSignInsComponent implements OnInit {
  protected readonly page = inject(SignInEventsPageService);
  private readonly language = inject(LanguageService).language;
  private readonly overview = inject(OwnerNotificationOverviewService).overview;

  protected readonly alertsNeedRecipient = computed(() => this.overview()?.securityAlertsReady === false);

  protected readonly pageLinks = SIGN_IN_EVENTS_PAGE_LINKS;
  protected readonly settingsPath = `/${AppPaths.SETTINGS}`;
  protected readonly notificationsFragment = SETTINGS_NOTIFICATIONS_FRAGMENT;

  ngOnInit(): void {
    this.page.load();
  }

  protected changePage(page: number): void {
    if (page === this.page.page()) return;
    this.page.load(page);
  }

  protected time(event: SignInEvent): string {
    return formatShortTimestamp(event.occurredUtc, this.language(), Date.now());
  }

  protected kindKey(event: SignInEvent): string {
    return SIGN_IN_EVENT_KIND_KEYS[event.kind] ?? SIGN_IN_EVENT_KIND_FALLBACK_KEY;
  }

  protected outcomeKey(event: SignInEvent): string | null {
    if (event.outcome === SIGN_IN_EVENT_ANNOUNCED || event.outcome === SIGN_IN_EVENT_REMINDER)
      return SIGN_IN_EVENT_OUTCOME_KEYS[event.outcome];
    return SIGN_IN_EVENT_OUTCOME_KINDS.includes(event.kind) ? (SIGN_IN_EVENT_OUTCOME_KEYS[event.outcome] ?? null) : null;
  }

  protected methodKey(event: SignInEvent): string | null {
    return event.method === null ? null : (SIGN_IN_EVENT_METHOD_KEYS[event.method] ?? null);
  }

  protected isLock(event: SignInEvent): boolean {
    return SIGN_IN_EVENT_LOCK_KINDS.includes(event.kind);
  }

  protected isFailed(event: SignInEvent): boolean {
    return event.outcome === SIGN_IN_EVENT_FAILED && !this.isLock(event);
  }

  protected platformKey(event: SignInEvent): string {
    return OWNER_DEVICE_PLATFORM_KEYS[event.platform] ?? OWNER_DEVICE_PLATFORM_FALLBACK_KEY;
  }

  protected browserKey(event: SignInEvent): string {
    return OWNER_DEVICE_BROWSER_KEYS[event.browser] ?? OWNER_DEVICE_BROWSER_FALLBACK_KEY;
  }
}
