// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to add an AI model. A model has two names: the exact name at the provider (it may contain a slash) and the id
 * in Distill (unique, no slash, not only dots, because it becomes part of a web address). The id is proposed from the
 * name at the provider, with a slash replaced, until the owner types an id himself. The entries are checked before
 * they are sent; a refusal of the API is explained inside the dialog. While the save runs, the dialog cannot be closed
 * (cancel is off and the opener refuses a dismiss); when it is destroyed during the save, no toast follows. Open it with
 * openGuardedDialog and the injector of the page, so it shares the page service.
 * @param providerChoice - The provider the owner chose; empty = the first provider
 * @param apiModelId - The text of the field "model at the provider"
 * @param modelName - The display name
 * @param typedModelId - The id the owner typed; ignored while the id was not touched
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { AiSettingsPageService } from '../../../../../application/ai-settings/ai-settings-page.service';
import { COMMON_SAVED_KEY } from '../../../../../domain/constants/common-keys.constants';
import { AiSettingsLimits } from '../../../../../domain/constants/ai-settings-limits.constants';
import { modelFormErrorKey, suggestModelId } from '../../../../../domain/helpers/model-form.helper';
import { ToastService } from '../../../../toast/toast.service';
import { ExplanationComponent } from '../../../../shared/explanation/explanation.component';

@Component({
  selector: 'app-model-add-dialog',
  imports: [TranslateModule, ExplanationComponent],
  templateUrl: './model-add-dialog.component.html',
  styleUrl: './model-add-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ModelAddDialogComponent {
  private readonly page = inject(AiSettingsPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  readonly activeModal = inject(NgbActiveModal);

  readonly idMaxLength = AiSettingsLimits.MODEL_ID_MAX_LENGTH;
  readonly apiIdMaxLength = AiSettingsLimits.API_MODEL_ID_MAX_LENGTH;
  readonly nameMaxLength = AiSettingsLimits.MODEL_NAME_MAX_LENGTH;

  readonly providers = this.page.providers;
  readonly providerChoice = signal('');
  readonly apiModelId = signal('');
  readonly modelName = signal('');
  readonly typedModelId = signal<string | null>(null);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);

  readonly providerId = computed(() => (this.providerChoice() !== '' ? this.providerChoice() : (this.providers()[0]?.providerId ?? '')));
  readonly modelId = computed(() => this.typedModelId() ?? suggestModelId(this.apiModelId()));

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const request = {
      modelId: this.modelId().trim(),
      modelName: this.modelName().trim(),
      apiModelId: this.apiModelId().trim(),
      providerId: this.providerId(),
    };
    const clientKey = modelFormErrorKey(request);
    if (clientKey !== null) {
      this.errorKey.set(clientKey);
      return;
    }
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .addModel(request)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe((key) => {
        this.busy.set(false);
        this.finish(key);
      });
  }

  /** Runs after busy is false again, because closing the dialog asks the opener, which refuses while busy() is true. */
  private finish(errorKey: string | null): void {
    if (errorKey === null) {
      this.toast.showSuccess(this.translate.instant(COMMON_SAVED_KEY));
      this.activeModal.close(true);
      return;
    }
    this.errorKey.set(errorKey);
  }
}
