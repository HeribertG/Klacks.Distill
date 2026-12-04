// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Benachrichtigungen" of the settings page: the switch for the messages over Telegram, the token of the owner's own bot, the
 * pairing with the owner's chat (the child component), the language of the messages, the address of Distill for the link in a
 * message, the quiet hours (read-only), where the channel stands and the test message. A change of the switch or the language is
 * saved at once; the address when the field is left or Enter is pressed and only when it was edited; the token with its own icon
 * command, because it is sent once: the field is cleared as soon as the save is sent and the token is never kept in a signal. Before
 * a bot is stored the form proposes the language of the page (unless the owner chose another one before) and the address the page is opened at; a proposal the owner changed or cleared stays that way while no bot is stored, and the shown values are saved with the token.
 * A save sends the stored values of the fields it does not change. The card provides the page services, so the data ends with it.
 * @param busy - A save is running
 * @param testing - A test message is on its way
 * @param errorKey - i18n key of the refusal of the last action; null when there is none
 * @param testKey - i18n key of how the last test message ended; null before one was sent
 * @param testSeconds - The seconds a refused test message names to wait; null when none
 * @param languageText - The language shown by the select
 * @param linkText - The raw text of the address field (kept as typed)
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, DOCUMENT, inject, linkedSignal, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { LanguageService } from '../../../application/preferences/language.service';
import { OwnerNotificationPairingService } from '../../../application/owner-notifications/owner-notification-pairing.service';
import { OwnerNotificationSettingsPageService } from '../../../application/owner-notifications/owner-notification-settings-page.service';
import { WriteResult } from '../../../application/shared/write-result.interface';
import { COMMON_SAVED_KEY } from '../../../domain/constants/common-keys.constants';
import {
  DEFAULT_NOTIFICATION_LANGUAGE,
  OWNER_NOTIFICATION_MIN_HOURS_BETWEEN_MESSAGES,
  OwnerNotificationChannelState,
} from '../../../domain/constants/owner-notifications.constants';
import { CORE_LANGUAGES, LANGUAGE_DISPLAY_NAMES } from '../../../domain/constants/ui-languages.constants';
import { formatShortTimestamp } from '../../../domain/helpers/date-format.helper';
import { isChannelProblem, ownerNotificationChannelStatusKey } from '../../../domain/helpers/owner-notification-channel-status.helper';
import { OwnerNotificationSettings } from '../../../domain/models/owner-notifications/owner-notification-settings.interface';
import { UpdateOwnerNotificationSettingsRequest } from '../../../domain/models/owner-notifications/update-owner-notification-settings-request.interface';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ToastService } from '../../toast/toast.service';
import { OWNER_NOTIFICATION_ICONS } from './owner-notification-icons.constants';
import { OwnerNotificationPairingComponent } from './owner-notification-pairing.component';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';

@Component({
  selector: 'app-owner-notification-settings-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, OwnerNotificationPairingComponent, ExplanationComponent],
  providers: [OwnerNotificationSettingsPageService, OwnerNotificationPairingService],
  templateUrl: './owner-notification-settings-card.component.html',
  styleUrl: './owner-notification-settings-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OwnerNotificationSettingsCardComponent implements OnInit {
  protected readonly page = inject(OwnerNotificationSettingsPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly uiLanguage = inject(LanguageService).language;
  private readonly origin = inject(DOCUMENT).location.origin;

  protected readonly icons = OWNER_NOTIFICATION_ICONS;
  protected readonly switchHintParams = { hours: OWNER_NOTIFICATION_MIN_HOURS_BETWEEN_MESSAGES };
  protected readonly languages = CORE_LANGUAGES.map((code) => ({ code, name: LANGUAGE_DISPLAY_NAMES[code] }));

  protected readonly busy = signal(false);
  protected readonly testing = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly testKey = signal<string | null>(null);
  protected readonly testSeconds = signal<number | null>(null);
  private readonly linkEdited = signal(false);

  protected readonly languageText = linkedSignal<{ stored: OwnerNotificationSettings | null; page: string }, string>({
    source: () => ({ stored: this.page.settings(), page: this.uiLanguage() }),
    computation: ({ stored, page }, previous) => {
      if (stored === null) return '';
      if (stored.hasBotToken || stored.language !== DEFAULT_NOTIFICATION_LANGUAGE) return stored.language;
      return previous === undefined || previous.source.stored === null ? page : previous.value;
    },
  });
  protected readonly linkText = linkedSignal<OwnerNotificationSettings | null, string>({
    source: () => this.page.settings(),
    computation: (stored, previous) => {
      if (stored === null) return '';
      if (stored.linkBaseUrl !== null) return stored.linkBaseUrl;
      if (stored.hasBotToken) return '';
      return previous === undefined || previous.source === null ? this.origin : previous.value;
    },
  });

  protected readonly statusKey = computed(() => {
    const stored = this.page.settings();
    return stored === null ? null : ownerNotificationChannelStatusKey(stored);
  });
  protected readonly statusIsProblem = computed(() => {
    const stored = this.page.settings();
    return stored !== null && isChannelProblem(stored.channelState);
  });
  protected readonly canTest = computed(() => {
    const stored = this.page.settings();
    return stored !== null && stored.paired && stored.channelState === OwnerNotificationChannelState.READY && !this.busy() && !this.testing();
  });
  protected readonly lastSent = computed(() => {
    const last = this.page.settings()?.lastSentUtc ?? null;
    return last === null ? null : { time: formatShortTimestamp(last, this.uiLanguage(), Date.now()) };
  });

  ngOnInit(): void {
    this.page.load();
  }

  protected onSwitch(input: HTMLInputElement): void {
    const stored = this.page.settings();
    if (stored === null || this.busy()) {
      input.checked = stored?.telegramEnabled ?? input.checked;
      return;
    }
    this.save(
      { telegramEnabled: input.checked, language: stored.language, linkBaseUrl: stored.linkBaseUrl, botToken: null },
      () => (input.checked = stored.telegramEnabled),
    );
  }

  protected onLanguage(select: HTMLSelectElement): void {
    const stored = this.page.settings();
    const language = this.languages.find((candidate) => candidate.code === select.value);
    if (stored === null || language === undefined || this.busy()) {
      select.value = this.languageText();
      return;
    }
    this.languageText.set(language.code);
    this.save(
      { telegramEnabled: stored.telegramEnabled, language: language.code, linkBaseUrl: stored.linkBaseUrl, botToken: null },
      () => this.languageText.set(stored.language),
    );
  }

  protected onLinkInput(value: string): void {
    this.linkText.set(value);
    this.linkEdited.set(true);
    this.errorKey.set(null);
  }

  protected commitLink(): void {
    const stored = this.page.settings();
    if (stored === null || this.busy() || !this.linkEdited()) return;
    this.save(
      { telegramEnabled: stored.telegramEnabled, language: stored.language, linkBaseUrl: this.linkText().trim() || null, botToken: null },
      () => undefined,
      () => this.linkEdited.set(false),
    );
  }

  protected saveToken(input: HTMLInputElement): void {
    const stored = this.page.settings();
    const token = input.value.trim();
    if (stored === null || this.busy() || token === '') return;
    input.value = '';
    this.save(
      { telegramEnabled: stored.telegramEnabled, language: this.languageText(), linkBaseUrl: this.linkText().trim() || null, botToken: token },
      () => undefined,
      () => this.linkEdited.set(false),
    );
  }

  protected removeBot(): void {
    const stored = this.page.settings();
    if (stored === null || this.busy()) return;
    this.save(
      { telegramEnabled: stored.telegramEnabled, language: stored.language, linkBaseUrl: stored.linkBaseUrl, botToken: '' },
      () => undefined,
    );
  }

  protected sendTest(): void {
    if (!this.canTest()) return;
    this.testing.set(true);
    this.testKey.set(null);
    this.errorKey.set(null);
    this.page
      .sendTest()
      .pipe(
        finalize(() => this.testing.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        this.testKey.set(result.textKey);
        this.testSeconds.set(result.seconds);
      });
  }

  protected statusParams(stored: OwnerNotificationSettings): Record<string, string> {
    return { name: stored.botUserName ?? '', zone: stored.timeZoneId, hours: stored.quietHours };
  }

  private save(request: UpdateOwnerNotificationSettingsRequest, onRefused: () => void, onSaved: () => void = () => undefined): void {
    this.busy.set(true);
    this.errorKey.set(null);
    this.testKey.set(null);
    this.watch(this.page.save(request), onRefused, onSaved);
  }

  private watch(save: Observable<WriteResult>, onRefused: () => void, onSaved: () => void): void {
    save
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.errorKey !== null) {
          this.errorKey.set(result.errorKey);
          onRefused();
          return;
        }
        onSaved();
        this.toast.showSuccess(this.translate.instant(COMMON_SAVED_KEY));
      });
  }
}
