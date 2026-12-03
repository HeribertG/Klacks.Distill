// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The bell of the header, before the sign-out icon: an icon command with a badge that sums the due situations Distill reports to its
 * owner (a note deadline today or tomorrow, an account that needs a new sign-in, a fetch failing for hours, the used-up daily token
 * budget). The badge is hot (attention) while something is open and red when the Telegram channel is broken (token refused, chat
 * unreachable). A click opens a small list with one line per kind and its count, each a link to the page where it is fixed, then one
 * line about Telegram and a link to the settings of the notifications; with nothing open it says so. Escape and a click outside close
 * it, a click on a link too. The list shows the same generic lines as the messages: counts only, never a name. The data comes from the
 * overview service, which the shell starts.
 * @param open - True while the list is shown
 */
import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { LanguageService } from '../../../application/preferences/language.service';
import { AppPaths, SETTINGS_NOTIFICATIONS_FRAGMENT } from '../../../domain/constants/app-paths.constants';
import { OwnerNotificationBellKeys, OwnerNotificationStateKeys } from '../../../domain/constants/owner-notification-error-keys.constants';
import {
  OWNER_NOTIFICATION_KIND_KEYS,
  OWNER_NOTIFICATION_KIND_TARGETS,
  OwnerNotificationChannelState,
} from '../../../domain/constants/owner-notifications.constants';
import { formatTime } from '../../../domain/helpers/date-format.helper';
import { isChannelProblem } from '../../../domain/helpers/owner-notification-channel-status.helper';
import { hasChannelProblem, openCount, orderedGroups } from '../../../domain/helpers/owner-notification-overview.helper';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { IconCommandTone } from '../../shared/icon-command/icon-command-tone.type';
import { NOTIFICATION_BELL_ICON } from './notification-bell-icons.constants';

const BADGE_LIMIT = 99;
const BADGE_OVERFLOW = `${BADGE_LIMIT}+`;

@Component({
  selector: 'app-notification-bell',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, RouterLink],
  templateUrl: './notification-bell.component.html',
  styleUrl: './notification-bell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(document:keydown.escape)': 'close()',
    '(document:click)': 'onDocumentClick($event)',
  },
})
export class NotificationBellComponent {
  private readonly overviewService = inject(OwnerNotificationOverviewService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly uiLanguage = inject(LanguageService).language;

  protected readonly icon = NOTIFICATION_BELL_ICON;
  protected readonly keys = OwnerNotificationBellKeys;
  protected readonly settingsPath = `/${AppPaths.SETTINGS}`;
  protected readonly settingsFragment = SETTINGS_NOTIFICATIONS_FRAGMENT;
  protected readonly open = signal(false);

  protected readonly lines = computed(() =>
    orderedGroups(this.overviewService.overview()).map((group) => ({
      kind: group.kind,
      count: group.count,
      textKey: OWNER_NOTIFICATION_KIND_KEYS[group.kind],
      target: OWNER_NOTIFICATION_KIND_TARGETS[group.kind],
    })),
  );
  protected readonly count = computed(() => openCount(this.overviewService.overview()));
  protected readonly problem = computed(() => hasChannelProblem(this.overviewService.overview()));
  protected readonly badge = computed(() => (this.count() > BADGE_LIMIT ? BADGE_OVERFLOW : String(this.count())));
  protected readonly tone = computed<IconCommandTone>(() => (this.problem() ? 'danger' : this.count() > 0 ? 'attention' : 'default'));
  protected readonly labelKey = computed(() => (this.count() > 0 ? OwnerNotificationBellKeys.LABEL_COUNT : OwnerNotificationBellKeys.LABEL));
  protected readonly channelLine = computed(() => {
    const overview = this.overviewService.overview();
    if (overview === null) return null;
    if (isChannelProblem(overview.channelState)) {
      const problemKey =
        overview.channelState === OwnerNotificationChannelState.TOKEN_REJECTED
          ? OwnerNotificationStateKeys.TOKEN_REJECTED
          : OwnerNotificationStateKeys.RECIPIENT_UNREACHABLE;
      return { key: problemKey, params: {} };
    }
    if (!overview.telegramConfigured) return { key: OwnerNotificationBellKeys.TELEGRAM_OFF, params: {} };
    if (overview.quietNow) return { key: OwnerNotificationBellKeys.QUIET, params: {} };
    if (overview.nextAllowedUtc !== null) {
      return { key: OwnerNotificationBellKeys.NEXT, params: { time: formatTime(overview.nextAllowedUtc, this.uiLanguage()) } };
    }
    return { key: OwnerNotificationBellKeys.TELEGRAM_ON, params: {} };
  });

  protected toggle(): void {
    this.open.update((state) => !state);
  }

  protected close(): void {
    this.open.set(false);
  }

  protected onDocumentClick(event: Event): void {
    if (this.open() && !this.host.nativeElement.contains(event.target as Node)) this.close();
  }
}
