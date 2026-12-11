// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Überblick" of the settings: the switch that lets the distiller write the one briefing sentence of each new note, and the pause
 * in hours after which Distill offers the briefing ("Seit deinem letzten Besuch"). No save button: the switch is saved as soon as it is
 * changed, the pause when the entry is committed (the field is left or Enter is pressed), never per keystroke, so a half-typed number
 * is never sent; a successful save shows a toast and reloads. The pause is a whole number from 1 to 24; a cleared field is refused
 * (never read as 0). A refusal of the entry or of the API is shown inline and the typed value stays (a refused switch goes back). The
 * switch is marked aria-disabled and the field read-only while a save runs, so one save runs at a time. The card provides the page
 * service, so the data ends with it.
 * @param pauseText - The raw text of the pause field (kept as typed)
 * @param busy - A save is running
 * @param pauseErrorKey - i18n key of the refusal of the entry; null when it is fine
 * @param saveErrorKey - i18n key of the refusal of the last save; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, linkedSignal, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { BriefingSettingsPageService } from '../../../../application/ai-settings/briefing-settings-page.service';
import { LanguageService } from '../../../../application/preferences/language.service';
import { BriefingLimits } from '../../../../domain/constants/briefing.constants';
import { COMMON_SAVED_KEY } from '../../../../domain/constants/common-keys.constants';
import { isValidBriefingPause, parseBriefingPause } from '../../../../domain/helpers/briefing-pause.helper';
import { formatCount } from '../../../../domain/helpers/number-format.helper';
import { BriefingSettings } from '../../../../domain/models/settings/briefing-settings.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';
import { ToastService } from '../../../toast/toast.service';

const PAUSE_ERROR_KEY = 'ai-settings.briefing.error.pause';

@Component({
  selector: 'app-briefing-settings-card',
  imports: [TranslateModule, ExplanationComponent],
  providers: [BriefingSettingsPageService],
  templateUrl: './briefing-settings-card.component.html',
  styleUrl: './briefing-settings-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BriefingSettingsCardComponent implements OnInit {
  protected readonly page = inject(BriefingSettingsPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly uiLanguage = inject(LanguageService).language;

  protected readonly pauseMin = BriefingLimits.PAUSE_MIN_HOURS;
  protected readonly pauseMax = BriefingLimits.PAUSE_MAX_HOURS;

  protected readonly pauseText = linkedSignal(() => String(this.page.settings()?.pauseHours ?? ''));
  protected readonly busy = signal(false);
  protected readonly pauseErrorKey = signal<string | null>(null);
  protected readonly saveErrorKey = signal<string | null>(null);

  protected readonly changed = computed(() => {
    const stored = this.page.settings();
    return stored !== null && this.pauseText().trim() !== String(stored.pauseHours);
  });
  protected readonly rangeParams = computed(() => ({
    min: formatCount(this.pauseMin, this.uiLanguage()),
    max: formatCount(this.pauseMax, this.uiLanguage()),
    default: formatCount(BriefingLimits.PAUSE_DEFAULT_HOURS, this.uiLanguage()),
  }));

  ngOnInit(): void {
    this.page.load();
  }

  protected onSwitch(input: HTMLInputElement): void {
    const stored = this.page.settings();
    if (stored === null || this.busy()) {
      input.checked = stored?.sentenceEnabled ?? input.checked;
      return;
    }
    this.save({ sentenceEnabled: input.checked, pauseHours: stored.pauseHours }, () => {
      input.checked = stored.sentenceEnabled;
    });
  }

  protected onPauseInput(value: string): void {
    this.pauseText.set(value);
    this.pauseErrorKey.set(null);
    this.saveErrorKey.set(null);
  }

  protected commit(): void {
    const stored = this.page.settings();
    if (stored === null || this.busy() || !this.changed()) return;
    this.saveErrorKey.set(null);
    const pause = parseBriefingPause(this.pauseText());
    if (!isValidBriefingPause(pause)) {
      this.pauseErrorKey.set(PAUSE_ERROR_KEY);
      return;
    }
    this.pauseErrorKey.set(null);
    this.save({ sentenceEnabled: stored.sentenceEnabled, pauseHours: pause }, () => undefined);
  }

  private save(request: BriefingSettings, onRefused: () => void): void {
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
