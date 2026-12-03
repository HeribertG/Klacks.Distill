// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The pairing block of the card "Benachrichtigungen": with a stored bot token it connects Distill with the owner's own chat. Idle:
 * the connect icon (or, when a chat is paired, the line about it with the icons to disconnect and to connect again). Waiting: the
 * link that opens the bot in Telegram (only while the pairing is open, only as the target of the link, never in a text, title or
 * toast), the minutes the code still works and the cancel icon. Received: when the message arrived and the last digits of the chat,
 * the question whether that is the owner's chat, a hint to cancel when the owner did not tap Start at that moment, and the icons
 * to confirm or cancel. Expired: the hint and the connect icon. Nothing here sends a chat number: confirm sends no value.
 * @param settings - The stored notification settings of the card
 * @param error - i18n key of the last refusal of a confirm or a disconnect; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { LanguageService } from '../../../application/preferences/language.service';
import { OwnerNotificationPairingService } from '../../../application/owner-notifications/owner-notification-pairing.service';
import { OwnerNotificationSettingsPageService } from '../../../application/owner-notifications/owner-notification-settings-page.service';
import { OwnerNotificationPairingKeys } from '../../../domain/constants/owner-notification-error-keys.constants';
import { formatShortTimestamp, formatTime } from '../../../domain/helpers/date-format.helper';
import { OwnerNotificationSettings } from '../../../domain/models/owner-notifications/owner-notification-settings.interface';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ToastService } from '../../toast/toast.service';
import { OWNER_NOTIFICATION_ICONS } from './owner-notification-icons.constants';

@Component({
  selector: 'app-owner-notification-pairing',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './owner-notification-pairing.component.html',
  styleUrl: './owner-notification-pairing.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OwnerNotificationPairingComponent {
  readonly settings = input.required<OwnerNotificationSettings>();

  protected readonly pairing = inject(OwnerNotificationPairingService);
  private readonly page = inject(OwnerNotificationSettingsPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly uiLanguage = inject(LanguageService).language;

  protected readonly icons = OWNER_NOTIFICATION_ICONS;
  protected readonly keys = OwnerNotificationPairingKeys;
  protected readonly error = signal<string | null>(null);

  protected readonly waitingParams = computed(() => ({ minutes: this.pairing.minutesLeft() }));
  protected readonly receivedParams = computed(() => {
    const received = this.pairing.received();
    return {
      time: formatTime(received?.receivedUtc ?? null, this.uiLanguage()),
      ending: received?.chatIdEnding ?? '',
    };
  });
  protected readonly pairedParams = computed(() => {
    const stored = this.settings();
    return { time: formatShortTimestamp(stored.pairedUtc, this.uiLanguage(), Date.now()), ending: stored.chatIdEnding ?? '' };
  });

  protected connect(): void {
    this.error.set(null);
    this.pairing.start();
  }

  protected cancel(): void {
    this.error.set(null);
    this.pairing.cancel();
  }

  protected confirm(): void {
    if (this.pairing.busy()) return;
    this.error.set(null);
    this.pairing
      .confirm()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.errorKey !== null) {
          this.error.set(result.errorKey);
          return;
        }
        this.toast.showSuccess(this.translate.instant(OwnerNotificationPairingKeys.CONFIRMED));
      });
  }

  protected disconnect(): void {
    this.error.set(null);
    this.page
      .removeRecipient()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.errorKey !== null) this.error.set(result.errorKey);
      });
  }
}
