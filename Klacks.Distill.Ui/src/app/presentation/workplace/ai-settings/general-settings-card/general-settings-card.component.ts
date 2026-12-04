// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Allgemein" of the AI settings: the daily token budget with today's use. There is no save button: the budget is saved
 * when the entry is committed (the field is left or Enter is pressed), never per keystroke or arrow-key step, so a half-typed
 * number is never sent; a successful save shows a toast. The language of the notes is not set here: it follows the language chosen in the
 * profile, so a save sends the stored note language unchanged. The budget field is required and takes whole numbers from 0
 * to 100000000; a cleared field is null and is refused (never read as 0), and 0 itself means that no AI call is made at
 * all, so it is only saved after a confirmation (cancelling puts the stored budget back). Entries are checked before they
 * are sent; a refusal of the entry or of the API is shown inline and the typed value stays. The field is read-only while a
 * save runs, so one save runs at a time. The same card holds the choice of the start greeting (switched off, fixed text only, or
 * written by the model): it is saved the moment another option is chosen, with the stored note language and the stored budget
 * (never a half-typed number), and the choice goes back to the stored value when the save fails.
 * @param budgetText - The raw text of the budget field (kept as typed, so a half-typed number is never overwritten)
 * @param busy - A save is running or is being confirmed
 * @param greetingChoice - The option of the start greeting that is shown as chosen
 */
import { ChangeDetectionStrategy, Component, computed, inject, Injector, linkedSignal, signal } from '@angular/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { LanguageService } from '../../../../application/preferences/language.service';
import { COMMON_SAVED_KEY } from '../../../../domain/constants/common-keys.constants';
import { AiSettingsLimits } from '../../../../domain/constants/ai-settings-limits.constants';
import { isValidBudget, parseBudget } from '../../../../domain/helpers/daily-budget.helper';
import { formatCount } from '../../../../domain/helpers/number-format.helper';
import { START_GREETING_MODE_OPTIONS } from '../../../../domain/constants/start-greeting-modes.constants';
import { StartGreetingMode } from '../../../../domain/models/settings/start-greeting-mode.type';
import { UpdateDistillSettingsRequest } from '../../../../domain/models/settings/update-distill-settings-request.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { ToastService } from '../../../toast/toast.service';

const BUDGET_ERROR_KEY = 'ai-settings.general.error.budget';
const ZERO_TITLE_KEY = 'ai-settings.general.budget-confirm-title';
const ZERO_MESSAGE_KEY = 'ai-settings.general.budget-confirm';
const ZERO_CONFIRM_KEY = 'ai-settings.general.budget-confirm-yes';
const DEFAULT_GREETING_MODE: StartGreetingMode = 'Model';

@Component({
  selector: 'app-general-settings-card',
  imports: [TranslateModule, ExplanationComponent],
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

  protected readonly budgetMin = AiSettingsLimits.DAILY_BUDGET_MIN;
  protected readonly budgetMax = AiSettingsLimits.DAILY_BUDGET_MAX;

  protected readonly budgetText = linkedSignal(() => String(this.page.settings()?.dailyTokenBudget ?? ''));
  protected readonly greetingOptions = START_GREETING_MODE_OPTIONS;
  protected readonly greetingChoice = linkedSignal<StartGreetingMode>(() => this.page.settings()?.startGreeting ?? DEFAULT_GREETING_MODE);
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
    this.saveErrorKey.set(null);
  }

  protected commit(): void {
    if (this.busy() || !this.changed()) return;
    const request = this.checkedRequest();
    if (request === null) return;
    this.busy.set(true);
    if (request.dailyTokenBudget === 0) {
      this.confirmZero(request);
      return;
    }
    this.send(request);
  }

  protected chooseGreeting(value: string): void {
    const stored = this.page.settings();
    const mode = this.greetingOptions.find((option) => option.mode === value)?.mode;
    if (stored === null || mode === undefined || mode === stored.startGreeting || this.busy()) return;
    this.greetingChoice.set(mode);
    this.saveErrorKey.set(null);
    this.busy.set(true);
    this.send({ noteLanguage: stored.noteLanguage, dailyTokenBudget: stored.dailyTokenBudget, startGreeting: mode });
  }

  private checkedRequest(): UpdateDistillSettingsRequest | null {
    this.saveErrorKey.set(null);
    const stored = this.page.settings();
    const budget = parseBudget(this.budgetText());
    this.budgetErrorKey.set(isValidBudget(budget) ? null : BUDGET_ERROR_KEY);
    if (stored === null || this.budgetErrorKey() !== null || budget === null) {
      return null;
    }
    return { noteLanguage: stored.noteLanguage, dailyTokenBudget: budget };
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
      () => this.cancelZero(),
    );
  }

  private cancelZero(): void {
    const stored = this.page.settings();
    if (stored !== null) {
      this.budgetText.set(String(stored.dailyTokenBudget));
    }
    this.busy.set(false);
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
        this.greetingChoice.set(this.page.settings()?.startGreeting ?? DEFAULT_GREETING_MODE);
      });
  }
}
