// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Modelle" of the AI settings: the configured models with their provider, whether they are switched on and which one is
 * the default (a filled star; the star of any other model is the command "use as default"), and the commands add (the plus in
 * the header) and delete (the trash icon, asked first; the default model has none and cannot be deleted). One action runs at a
 * time, so a double click cannot send twice. A refusal of the API is shown above the list, in plain words, until the next
 * action starts.
 * @param busyModelId - The model whose action is running or being confirmed; null when none
 * @param actionErrorKey - i18n key of the error text of the last action; null when it worked
 */
import { ChangeDetectionStrategy, Component, computed, inject, Injector, signal } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { LlmModel } from '../../../../domain/models/llm/llm-model.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { IconStarComponent } from '../../../icons/icon-star.component';
import { MODEL_ICONS } from './model-icons.constants';
import { ModelAddDialogComponent } from './model-add-dialog/model-add-dialog.component';

const ADD_DIALOG_TITLE_ID = 'model-add-title';
const DELETE_TITLE_KEY = 'ai-settings.model.delete-title';
const DELETE_MESSAGE_KEY = 'ai-settings.model.delete-message';
const DELETE_CONFIRM_KEY = 'ai-settings.model.delete';

@Component({
  selector: 'app-models-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, IconStarComponent],
  templateUrl: './models-card.component.html',
  styleUrl: './models-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ModelsCardComponent {
  protected readonly page = inject(AiSettingsPageService);
  protected readonly icons = MODEL_ICONS;
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly translate = inject(TranslateService);

  protected readonly busyModelId = signal<string | null>(null);
  protected readonly actionErrorKey = signal<string | null>(null);
  protected readonly hasDefault = computed(() => this.page.models().some((model) => model.isDefault));

  protected providerName(providerId: string): string {
    return this.page.providers().find((provider) => provider.providerId === providerId)?.providerName ?? providerId;
  }

  protected add(): void {
    this.actionErrorKey.set(null);
    openGuardedDialog(this.modal, ModelAddDialogComponent, { injector: this.injector, titleId: ADD_DIALOG_TITLE_ID });
  }

  protected makeDefault(model: LlmModel): void {
    if (this.begin(model)) {
      this.finish(this.page.setDefaultModel(model.modelId));
    }
  }

  protected remove(model: LlmModel): void {
    if (!this.begin(model)) return;
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: DELETE_TITLE_KEY,
          message: this.translate.instant(DELETE_MESSAGE_KEY, { name: model.modelName }),
          confirmKey: DELETE_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => this.finish(this.page.deleteModel(model.modelId)),
      () => this.busyModelId.set(null),
    );
  }

  private begin(model: LlmModel): boolean {
    if (this.busyModelId() !== null) return false;
    this.busyModelId.set(model.modelId);
    this.actionErrorKey.set(null);
    return true;
  }

  private finish(call: Observable<string | null>): void {
    call.pipe(finalize(() => this.busyModelId.set(null))).subscribe((key) => this.actionErrorKey.set(key));
  }
}
