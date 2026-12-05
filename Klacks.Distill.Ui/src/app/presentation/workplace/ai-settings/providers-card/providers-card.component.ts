// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Anbieter" of the AI settings: the AI providers with their address, whether a key is stored (the key itself is never
 * shown) and whether they are switched on, both as icons with a tooltip and a hidden text, with one sentence about what a
 * cloud provider receives. The commands are icons: the plus in the header opens the dialog to add a provider, the magnifier next
 * to it opens the dialog that discovers known providers, the pencil of a
 * row opens the edit dialog, and the trash icon of a row deletes the provider after a question (its models are deleted with
 * it). The trash is off, with the reason as its tooltip, while a model of the provider is the default model. The dialogs share
 * the page service through the injector of this card. While a dialog saves, it cannot be closed (Esc, backdrop), except when
 * the session has ended; it closes when the page ends. One action runs at a time, so a double click cannot send twice. A
 * refusal of the API is shown above the list, in plain words, until the next action starts.
 * @param busyProviderId - The provider whose delete is running or being confirmed; null when none
 * @param actionErrorKey - i18n key of the error text of the last delete; null when it worked
 * @param defaultProviderIds - The ids of the providers that own the default model
 * @param addTone - The plus is marked (attention) while the list is loaded and empty, so adding is the next step
 */
import { ChangeDetectionStrategy, Component, computed, inject, Injector, signal } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { LlmProvider } from '../../../../domain/models/llm/llm-provider.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { ToastService } from '../../../toast/toast.service';
import { LARGE_DIALOG } from '../../../shared/dialog/dialog-sizes.constants';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { IconCommandTone } from '../../../shared/icon-command/icon-command-tone.type';
import { PROVIDER_ICONS } from './provider-icons.constants';
import { ProviderAddDialogComponent } from './provider-add-dialog/provider-add-dialog.component';
import { ProviderDiscoverDialogComponent } from './provider-discover-dialog/provider-discover-dialog.component';
import { ProviderEditDialogComponent } from './provider-edit-dialog/provider-edit-dialog.component';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const EDIT_DIALOG_TITLE_ID = 'provider-edit-title';
const ADD_DIALOG_TITLE_ID = 'provider-add-title';
const DISCOVER_DIALOG_TITLE_ID = 'provider-discover-title';
const DELETE_TITLE_KEY = 'ai-settings.provider.delete-title';
const DELETE_MESSAGE_KEY = 'ai-settings.provider.delete-message';
const DELETE_CONFIRM_KEY = 'ai-settings.provider.delete';
const DELETED_KEY = 'ai-settings.provider.deleted';

@Component({
  selector: 'app-providers-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, ExplanationComponent],
  templateUrl: './providers-card.component.html',
  styleUrl: './providers-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProvidersCardComponent {
  protected readonly page = inject(AiSettingsPageService);
  protected readonly icons = PROVIDER_ICONS;
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly translate = inject(TranslateService);
  private readonly toast = inject(ToastService);

  protected readonly busyProviderId = signal<string | null>(null);
  protected readonly actionErrorKey = signal<string | null>(null);
  protected readonly addTone = computed<IconCommandTone>(() =>
    this.page.providers().length === 0 && !this.page.loading() && this.page.loadErrorKey() === null ? 'attention' : 'default',
  );
  protected readonly defaultProviderIds = computed(
    () => new Set(this.page.models().filter((model) => model.isDefault).map((model) => model.providerId)),
  );

  protected add(): void {
    this.actionErrorKey.set(null);
    openGuardedDialog(this.modal, ProviderAddDialogComponent, { injector: this.injector, titleId: ADD_DIALOG_TITLE_ID });
  }

  protected discover(): void {
    this.actionErrorKey.set(null);
    openGuardedDialog(this.modal, ProviderDiscoverDialogComponent, {
      injector: this.injector,
      titleId: DISCOVER_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
    });
  }

  protected edit(provider: LlmProvider): void {
    openGuardedDialog(this.modal, ProviderEditDialogComponent, {
      injector: this.injector,
      titleId: EDIT_DIALOG_TITLE_ID,
      configure: (dialog) => dialog.configure(provider),
    });
  }

  protected remove(provider: LlmProvider): void {
    if (this.busyProviderId() !== null || this.defaultProviderIds().has(provider.providerId)) return;
    this.busyProviderId.set(provider.providerId);
    this.actionErrorKey.set(null);
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: DELETE_TITLE_KEY,
          message: this.translate.instant(DELETE_MESSAGE_KEY, { name: provider.providerName }),
          confirmKey: DELETE_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => this.delete(provider),
      () => this.busyProviderId.set(null),
    );
  }

  private delete(provider: LlmProvider): void {
    this.page
      .deleteProvider(provider.providerId)
      .pipe(finalize(() => this.busyProviderId.set(null)))
      .subscribe((key) => {
        this.actionErrorKey.set(key);
        if (key === null) {
          this.toast.showSuccess(this.translate.instant(DELETED_KEY));
        }
      });
  }
}
