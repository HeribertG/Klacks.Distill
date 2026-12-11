// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The notice at the top of every signed-in page while no security alert can reach the owner (F47, owner decision 2026-12-11): the bell's
 * overview says securityAlertsReady = false (no Telegram bot with a paired chat, the bot or chat refused, or in the local mode the switch
 * off). Then Distill cannot tell the owner about a new sign-in or an announced change of the way in. It is a missing setup, not an
 * incident, so it is yellow (warning), not red (owner decision 2026-12-11: red stays for real incidents). It links to the card
 * "Notifications" of the settings. While the voice is ready a speaker reads a fixed, reviewed explanation aloud (never text made up by
 * the language model, so the security wording is the same every time). Nothing shows before the first overview has arrived.
 */
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { OwnerNotificationOverviewService } from '../../../application/owner-notifications/owner-notification-overview.service';
import { AppPaths, SETTINGS_NOTIFICATIONS_FRAGMENT } from '../../../domain/constants/app-paths.constants';
import { EXPLANATION_ICONS } from '../../shared/explanation/explanation-icons.constants';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';

const ALERTS_MISSING_SPEECH_ID = 'alerts-missing-banner';
const ALERTS_MISSING_SPOKEN_KEY = 'notifications.alerts-missing.spoken';

@Component({
  selector: 'app-alerts-missing-banner',
  imports: [TranslateModule, RouterLink, FaIconComponent, IconCommandDirective],
  templateUrl: './alerts-missing-banner.component.html',
  styleUrl: './security-banner.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AlertsMissingBannerComponent {
  private readonly overview = inject(OwnerNotificationOverviewService).overview;
  private readonly speech = inject(AssistantSpeechService);
  private readonly translate = inject(TranslateService);

  protected readonly shown = computed(() => this.overview()?.securityAlertsReady === false);
  protected readonly settingsPath = `/${AppPaths.SETTINGS}`;
  protected readonly notificationsFragment = SETTINGS_NOTIFICATIONS_FRAGMENT;
  protected readonly icons = EXPLANATION_ICONS;
  protected readonly voiceReady = computed(() => this.speech.status()?.ready === true);
  protected readonly reading = computed(() => this.speech.explanationSpoken() === ALERTS_MISSING_SPEECH_ID);

  protected read(): void {
    if (!this.voiceReady()) return;
    this.speech.readExplanation(ALERTS_MISSING_SPEECH_ID, this.translate.instant(ALERTS_MISSING_SPOKEN_KEY));
  }

  protected stop(): void {
    this.speech.stop();
  }
}
