// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Allgemein" of the AI settings: the daily token budget with today's use, and the save icon in the header, which is
 * switched off while nothing differs from the stored settings. The language of the notes is not set here: it follows the
 * language chosen in the profile, so a save sends the stored note language unchanged. The budget field is required and
 * takes whole numbers from 0 to 100000000; a cleared field is null and is refused (never read as 0), and 0 itself means
 * that no AI call is made at all, so it is only saved after
 * a confirmation. Entries are checked before they are sent; a refusal of the API is shown inline. One save runs at a
 * time.
 * @param budgetText - The raw text of the budget field (kept as typed, so a half-typed number is never overwritten)
 * @param pseudonymize - The switch "Pseudonymise assistant requests"; unlike the budget it is saved at once when it is flipped (with the
 * stored budget, never the typed one), and flips back when the save fails
 * @param switching - The save of the switch is running
 * @param busy - A save is running or is being confirmed
 */
import { ChangeDetectionStrategy, Component, computed, inject, Injector, linkedSignal, signal } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { LanguageService } from '../../../../application/preferences/language.service';
import { COMMON_SAVED_KEY } from '../../../../domain/constants/common-keys.constants';
import { AiSettingsLimits } from '../../../../domain/constants/ai-settings-limits.constants';
import { isValidBudget, parseBudget } from '../../../../domain/helpers/daily-budget.helper';
import { formatCount } from '../../../../domain/helpers/number-format.helper';
import { UpdateDistillSettingsRequest } from '../../../../domain/models/settings/update-distill-settings-request.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { ToastService } from '../../../toast/toast.service';
import { GENERAL_ICONS } from './general-icons.constants';

const BUDGET_ERROR_KEY = 'ai-settings.general.error.budget';
const ZERO_TITLE_KEY = 'ai-settings.general.budget-confirm-title';
const ZERO_MESSAGE_KEY = 'ai-settings.general.budget-confirm';
const ZERO_CONFIRM_KEY = 'ai-settings.general.budget-confirm-yes';

@Component({
  selector: 'app-general-settings-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './general-settings-card.component.html',
  styleUrl: './general-settings-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GeneralSettingsCardComponent {
  protected readonly page = inject(AiSettingsPageService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly uiLanguage = inject(LanguageService).language;

  protected readonly icons = GENERAL_ICONS;
  protected readonly budgetMin = AiSettingsLimits.DAILY_BUDGET_MIN;
  protected readonly budgetMax = AiSettingsLimits.DAILY_BUDGET_MAX;

  protected readonly budgetText = linkedSignal<number | undefined, string>({
    source: () => this.page.settings()?.dailyTokenBudget,
    computation: (stored, previous) => (previous !== undefined && previous.source === stored ? previous.value : String(stored ?? '')),
  });
  protected readonly pseudonymize = linkedSignal(() => this.page.settings()?.assistantPseudonymize ?? true);
  protected readonly switching = signal(false);
  protected readonly busy = signal(false);
  protected readonly budgetErrorKey = signal<string | null>(null);
  protected readonly saveErrorKey = signal<string | null>(null);

  protected readonly changed = computed(() => {
    const stored = this.page.settings();
    return stored !== null && this.budgetText().trim() !== String(stored.dailyTokenBudget);
  });
  protected readonly zeroSelected = computed(() => parseBudget(this.budgetText()) === 0);
  protected readonly rangeParams = computed(() => ({
    min: formatCount(this.budgetMin, this.uiLanguage()),
    max: formatCount(this.budgetMax, this.uiLanguage()),
  }));
  protected readonly usedParams = computed(() => {
    const settings = this.page.settings();
    return {
      used: formatCount(settings?.tokensUsedToday ?? 0, this.uiLanguage()),
      budget: formatCount(settings?.dailyTokenBudget ?? 0, this.uiLanguage()),
    };
  });

  protected onBudgetInput(value: string): void {
    this.budgetText.set(value);
    this.budgetErrorKey.set(null);
  }

  protected onPseudonymizeChange(checked: boolean): void {
    const stored = this.page.settings();
    if (stored === null || this.busy() || this.switching()) return;
    this.pseudonymize.set(checked);
    this.switching.set(true);
    this.saveErrorKey.set(null);
    this.page
      .saveSettings({ noteLanguage: stored.noteLanguage, dailyTokenBudget: stored.dailyTokenBudget, assistantPseudonymize: checked })
      .pipe(finalize(() => this.switching.set(false)))
      .subscribe((key) => {
        if (key === null) {
          this.toast.showSuccess(this.translate.instant(COMMON_SAVED_KEY));
          return;
        }
        this.pseudonymize.set(stored.assistantPseudonymize);
        this.saveErrorKey.set(key);
      });
  }

  protected save(event: Event): void {
    event.preventDefault();
    if (this.busy() || this.switching()) return;
    const request = this.checkedRequest();
    if (request === null) return;
    this.busy.set(true);
    if (request.dailyTokenBudget === 0) {
      this.confirmZero(request);
      return;
    }
    this.send(request);
  }

  private checkedRequest(): UpdateDistillSettingsRequest | null {
    this.saveErrorKey.set(null);
    const stored = this.page.settings();
    const budget = parseBudget(this.budgetText());
    this.budgetErrorKey.set(isValidBudget(budget) ? null : BUDGET_ERROR_KEY);
    if (stored === null || this.budgetErrorKey() !== null || budget === null) {
      return null;
    }
    return { noteLanguage: stored.noteLanguage, dailyTokenBudget: budget, assistantPseudonymize: this.pseudonymize() };
  }

  private confirmZero(request: UpdateDistillSettingsRequest): void {
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: ZERO_TITLE_KEY,
          message: this.translate.instant(ZERO_MESSAGE_KEY),
          confirmKey: ZERO_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => this.send(request),
      () => this.busy.set(false),
    );
  }

  private send(request: UpdateDistillSettingsRequest): void {
    this.page
      .saveSettings(request)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe((key) => {
        if (key === null) {
          this.toast.showSuccess(this.translate.instant(COMMON_SAVED_KEY));
          return;
        }
        this.saveErrorKey.set(key);
      });
  }
}
