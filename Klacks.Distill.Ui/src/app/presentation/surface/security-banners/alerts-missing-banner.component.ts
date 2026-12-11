// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The warning at the top of every signed-in page while no security alert can reach the owner (F47, owner decision 2026-12-11): the bell's
 * overview says securityAlertsReady = false (no Telegram bot with a paired chat, the bot or chat refused, or in the local mode the switch
 * off). Then Distill cannot tell the owner about a new sign-in or an announced change of the way in, and the owner would not know when
 * to cancel. It links to the card "Notifications" of the settings. Nothing shows before the first overview has arrived.
 */
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { AppPaths, SETTINGS_NOTIFICATIONS_FRAGMENT } from '../../../domain/constants/app-paths.constants';

@Component({
  selector: 'app-alerts-missing-banner',
  imports: [TranslateModule, RouterLink],
  templateUrl: './alerts-missing-banner.component.html',
  styleUrl: './security-banner.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AlertsMissingBannerComponent {
  private readonly overview = inject(OwnerNotificationOverviewService).overview;

  protected readonly shown = computed(() => this.overview()?.securityAlertsReady === false);
  protected readonly settingsPath = `/${AppPaths.SETTINGS}`;
  protected readonly notificationsFragment = SETTINGS_NOTIFICATIONS_FRAGMENT;
}
