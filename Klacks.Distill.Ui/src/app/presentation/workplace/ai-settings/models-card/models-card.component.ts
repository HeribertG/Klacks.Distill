// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Modelle" of the AI settings page: the configured models with their provider, which one is the default, and the
 * actions add, use as default and delete (asked first; the default model cannot be deleted). One action runs at a
 * time, so a double click cannot send twice. A refusal of the API is shown above the table, in plain words.
 * @param busyModelId - The model whose action is running or being confirmed; null when none
 * @param actionErrorKey - i18n key of the error text of the last action; null when it worked
 */
import { ChangeDetectionStrategy, Component, computed, inject, Injector, signal } from '@angular/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { LlmModel } from '../../../../domain/models/llm/llm-model.interface';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { ModelAddDialogComponent } from './model-add-dialog/model-add-dialog.component';

const DELETE_TITLE_KEY = 'ai-settings.model.delete-title';
const DELETE_MESSAGE_KEY = 'ai-settings.model.delete-message';
const DELETE_CONFIRM_KEY = 'ai-settings.model.delete';

@Component({
  selector: 'app-models-card',
  imports: [TranslateModule],
  templateUrl: './models-card.component.html',
  styleUrl: './models-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ModelsCardComponent {
  protected readonly page = inject(AiSettingsPageService);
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
    this.modal.open(ModelAddDialogComponent, { injector: this.injector, ariaLabelledBy: 'model-add-title' });
  }

  protected makeDefault(model: LlmModel): void {
    if (this.begin(model)) {
      this.finish(this.page.setDefaultModel(model.modelId));
    }
  }

  protected remove(model: LlmModel): void {
    if (!this.begin(model)) return;
    const dialog = this.modal.open(ConfirmDialogComponent);
    (dialog.componentInstance as ConfirmDialogComponent).configure({
      titleKey: DELETE_TITLE_KEY,
      message: this.translate.instant(DELETE_MESSAGE_KEY, { name: model.modelName }),
      confirmKey: DELETE_CONFIRM_KEY,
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
