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
 * refusal of the API is shown above the list, in plain words, until the next action starts. When the add or the edit dialog
 * saved a key, the card asks that provider for its models and tests them at once (the same model update as the button of the
 * models card, for this provider only) and shows the answer in the result dialog of the model update; when an update already
 * runs or it fails, the reason is shown above the list instead. After the result dialog of an update that followed a saved key (the
 * update may have made a model the default), the card tells the channel setup guide that the AI step may be done: the guide asks the
 * server whether it may open by itself now, also on this page, and otherwise reads its state again (so a welcome that still names
 * the AI step goes away). It never opens behind the result dialog.
 * While the IT locked the AI providers (a company server), the card shows only the list and a note: no plus, no magnifier,
 * no pencil and no trash, and no empty text that points to the hidden plus.
 * @param busyProviderId - The provider whose delete is running or being confirmed; null when none
 * @param actionErrorKey - i18n key of the error text of the last delete; null when it worked
 * @param defaultProviderIds - The ids of the providers that own the default model
 * @param addTone - The plus is marked (attention) while the list is loaded and empty, so adding is the next step
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, Injector, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { ChannelSetupGuideService } from '../../../../application/channel-setup/channel-setup-guide.service';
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
import { ModelSyncOutcome } from '../../../../application/ai-settings/model-sync-outcome.interface';
import { ModelSyncResultDialogComponent } from '../models-card/model-sync-result-dialog/model-sync-result-dialog.component';
import { ProviderDialogClose } from './provider-dialog-close.interface';

const EDIT_DIALOG_TITLE_ID = 'provider-edit-title';
const ADD_DIALOG_TITLE_ID = 'provider-add-title';
const DISCOVER_DIALOG_TITLE_ID = 'provider-discover-title';
const DELETE_TITLE_KEY = 'ai-settings.provider.delete-title';
const DELETE_MESSAGE_KEY = 'ai-settings.provider.delete-message';
const DELETE_CONFIRM_KEY = 'ai-settings.provider.delete';
const DELETED_KEY = 'ai-settings.provider.deleted';
const SYNC_DIALOG_TITLE_ID = 'model-sync-title';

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
  private readonly destroyRef = inject(DestroyRef);
  private readonly channelGuide = inject(ChannelSetupGuideService);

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
    const dialog = openGuardedDialog(this.modal, ProviderAddDialogComponent, { injector: this.injector, titleId: ADD_DIALOG_TITLE_ID });
    dialog.result.then((close: unknown) => this.syncAfterKeySaved(close), () => undefined);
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
    const dialog = openGuardedDialog(this.modal, ProviderEditDialogComponent, {
      injector: this.injector,
      titleId: EDIT_DIALOG_TITLE_ID,
      configure: (shown) => shown.configure(provider),
    });
    dialog.result.then((close: unknown) => this.syncAfterKeySaved(close), () => undefined);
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

  private syncAfterKeySaved(close: unknown): void {
    const providerId = (close as ProviderDialogClose | null | undefined)?.keySavedFor ?? null;
    if (providerId === null) return;
    this.actionErrorKey.set(null);
    this.page
      .syncProviderModels(providerId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((outcome) => this.showSyncOutcome(outcome));
  }

  private showSyncOutcome(outcome: ModelSyncOutcome): void {
    if (outcome.sessionEnded) return;
    if (outcome.result === null) {
      this.actionErrorKey.set(outcome.errorKey);
      return;
    }
    const result = outcome.result;
    const dialog = openGuardedDialog(this.modal, ModelSyncResultDialogComponent, {
      injector: this.injector,
      titleId: SYNC_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      configure: (shown) => shown.configure(result),
    });
    const aiStepDone = (): void => this.channelGuide.offerAfterAiStep();
    dialog.result.then(aiStepDone, aiStepDone);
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
