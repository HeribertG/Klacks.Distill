// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Read automatically" of the AI settings: the switch for the automatic reading and its interval in minutes, with a line
 * about the last pass and the next one. There is no save button: the switch is saved as soon as it is changed, the interval when
 * the entry is committed (the field is left or Enter is pressed), never per keystroke or arrow-key step, so a half-typed number is
 * never sent; a successful save shows a toast and reloads. The interval is a whole number from 5 to 1440; a cleared field is null
 * and is refused (never read as 0). Entries are checked before they are sent; a refusal of the entry or of the API is shown inline
 * and the typed value stays (a refused switch goes back). The switch is marked aria-disabled and the field read-only while a save runs, so one save runs at a time.
 * When the server configuration switches the automatic reading off, the card says so in words. The card provides the page service,
 * so the data ends with it.
 * @param intervalText - The raw text of the interval field (kept as typed, so a half-typed number is never overwritten)
 * @param busy - A save is running
 * @param intervalErrorKey - i18n key of the refusal of the entry; null when it is fine
 * @param saveErrorKey - i18n key of the refusal of the last save; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, linkedSignal, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { PollingSettingsPageService } from '../../../../application/ai-settings/polling-settings-page.service';
import { LanguageService } from '../../../../application/preferences/language.service';
import { COMMON_SAVED_KEY } from '../../../../domain/constants/common-keys.constants';
import { PollingLimits } from '../../../../domain/constants/polling-limits.constants';
import { formatShortTimestamp } from '../../../../domain/helpers/date-format.helper';
import { formatCount } from '../../../../domain/helpers/number-format.helper';
import { isValidPollInterval, parsePollInterval } from '../../../../domain/helpers/poll-interval.helper';
import { UpdatePollingSettingsRequest } from '../../../../domain/models/settings/update-polling-settings-request.interface';
import { ToastService } from '../../../toast/toast.service';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const INTERVAL_ERROR_KEY = 'ai-settings.polling.error.interval';

@Component({
  selector: 'app-polling-settings-card',
  imports: [TranslateModule, ExplanationComponent],
  providers: [PollingSettingsPageService],
  templateUrl: './polling-settings-card.component.html',
  styleUrl: './polling-settings-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PollingSettingsCardComponent implements OnInit {
  protected readonly page = inject(PollingSettingsPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly uiLanguage = inject(LanguageService).language;

  protected readonly intervalMin = PollingLimits.INTERVAL_MIN_MINUTES;
  protected readonly intervalMax = PollingLimits.INTERVAL_MAX_MINUTES;

  protected readonly intervalText = linkedSignal(() => String(this.page.settings()?.pollIntervalMinutes ?? ''));
  protected readonly busy = signal(false);
  protected readonly intervalErrorKey = signal<string | null>(null);
  protected readonly saveErrorKey = signal<string | null>(null);

  protected readonly changed = computed(() => {
    const stored = this.page.settings();
    return stored !== null && this.intervalText().trim() !== String(stored.pollIntervalMinutes);
  });
  protected readonly rangeParams = computed(() => ({
    min: formatCount(this.intervalMin, this.uiLanguage()),
    max: formatCount(this.intervalMax, this.uiLanguage()),
    default: formatCount(PollingLimits.INTERVAL_DEFAULT_MINUTES, this.uiLanguage()),
  }));
  protected readonly passParams = computed(() => {
    const last = this.page.status()?.lastPass?.finishedUtc ?? null;
    const next = this.page.nextPass();
    const now = Date.now();
    return {
      last: formatShortTimestamp(last, this.uiLanguage(), now),
      next: next === null ? '' : formatShortTimestamp(new Date(next).toISOString(), this.uiLanguage(), now),
    };
  });
  protected readonly nextIsDue = computed(() => {
    const next = this.page.nextPass();
    return next !== null && next <= Date.now();
  });

  ngOnInit(): void {
    this.page.load();
  }

  protected onSwitch(input: HTMLInputElement): void {
    const stored = this.page.settings();
    if (stored === null || this.busy()) {
      input.checked = stored?.autoPollingEnabled ?? input.checked;
      return;
    }
    this.save({ autoPollingEnabled: input.checked, pollIntervalMinutes: stored.pollIntervalMinutes }, () => {
      input.checked = stored.autoPollingEnabled;
    });
  }

  protected onIntervalInput(value: string): void {
    this.intervalText.set(value);
    this.intervalErrorKey.set(null);
    this.saveErrorKey.set(null);
  }

  protected commit(): void {
    const stored = this.page.settings();
    if (stored === null || this.busy() || !this.changed()) return;
    this.saveErrorKey.set(null);
    const interval = parsePollInterval(this.intervalText());
    if (!isValidPollInterval(interval)) {
      this.intervalErrorKey.set(INTERVAL_ERROR_KEY);
      return;
    }
    this.intervalErrorKey.set(null);
    this.save({ autoPollingEnabled: stored.autoPollingEnabled, pollIntervalMinutes: interval }, () => undefined);
  }

  private save(request: UpdatePollingSettingsRequest, onRefused: () => void): void {
    this.busy.set(true);
    this.saveErrorKey.set(null);
    this.page
      .save(request)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.errorKey !== null) {
          this.saveErrorKey.set(result.errorKey);
          onRefused();
          return;
        }
        this.toast.showSuccess(this.translate.instant(COMMON_SAVED_KEY));
      });
  }
}
