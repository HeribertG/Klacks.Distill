// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Modelle" of the AI settings: the configured models with their provider, whether they are switched on and which one is
 * the default (a filled star; the star of any other model is the command "use as default"), and the commands add (the plus in
 * the header), update (the arrows in the header: asks every enabled provider for its models, one request that can take
 * minutes, and shows the answer in a dialog), switch on or off (the power icon of a row; the default model cannot be switched
 * off and says why: its icon is aria-disabled, so it stays reachable by keyboard and the reason is read out, and a click does
 * nothing) and delete (the trash icon, asked first; the default model has none and cannot be deleted). One model action runs
 * at a time and one update runs at a time, so a double click cannot send twice. While the update runs, its icon is disabled
 * and busy and a status line says that it can take minutes and that leaving the page ends it. A refusal of the API is shown
 * above the list, in plain words, until the next action starts. When the card ends during the update, the request is dropped
 * and no dialog opens. Once a model became the default, and once the result dialog of an update closed (an update may make a model
 * the default), the card tells the channel setup guide that the AI step may be done, so the guide can open by itself on this page.
 * @param busyModelId - The model whose action is running or being confirmed; null when none
 * @param actionErrorKey - i18n key of the error text of the last action or update; null when it worked
 * @param syncing - True while a model update runs
 * @param addTone - The plus is marked (attention) while the list is loaded and empty and a provider exists, so adding is the next step
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  Injector,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { ChannelSetupGuideService } from '../../../../application/channel-setup/channel-setup-guide.service';
import { ModelSyncOutcome } from '../../../../application/ai-settings/model-sync-outcome.interface';
import { LlmModel } from '../../../../domain/models/llm/llm-model.interface';
import { ModelSyncResult } from '../../../../domain/models/llm/model-sync-result.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { LARGE_DIALOG } from '../../../shared/dialog/dialog-sizes.constants';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { IconCommandTone } from '../../../shared/icon-command/icon-command-tone.type';
import { IconStarComponent } from '../../../icons/icon-star.component';
import { MODEL_ICONS } from './model-icons.constants';
import { ModelAddDialogComponent } from './model-add-dialog/model-add-dialog.component';
import { ModelSyncResultDialogComponent } from './model-sync-result-dialog/model-sync-result-dialog.component';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const ADD_DIALOG_TITLE_ID = 'model-add-title';
const SYNC_DIALOG_TITLE_ID = 'model-sync-title';
const DELETE_TITLE_KEY = 'ai-settings.model.delete-title';
const DELETE_MESSAGE_KEY = 'ai-settings.model.delete-message';
const DELETE_CONFIRM_KEY = 'ai-settings.model.delete';
const STATE_ON_KEY = 'ai-settings.model.state-on';
const STATE_OFF_KEY = 'ai-settings.model.state-off';
const STATE_ON_PROVIDER_OFF_KEY = 'ai-settings.model.state-on-provider-off';
const SWITCH_ON_KEY = 'ai-settings.model.switch-on-label';
const SWITCH_OFF_KEY = 'ai-settings.model.switch-off-label';
const SWITCH_OFF_BLOCKED_KEY = 'ai-settings.model.switch-off-blocked-label';

@Component({
  selector: 'app-models-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, IconStarComponent, ExplanationComponent],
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
  private readonly destroyRef = inject(DestroyRef);
  private readonly channelGuide = inject(ChannelSetupGuideService);
  private readonly syncButton = viewChild<ElementRef<HTMLButtonElement>>('syncButton');

  protected readonly syncing = this.page.modelSyncRunning;
  protected readonly busyModelId = signal<string | null>(null);
  protected readonly actionErrorKey = signal<string | null>(null);
  protected readonly hasDefault = computed(() => this.page.models().some((model) => model.isDefault));
  protected readonly addTone = computed<IconCommandTone>(() =>
    this.page.models().length === 0 && this.page.providers().length > 0 && !this.page.loading() && this.page.loadErrorKey() === null
      ? 'attention'
      : 'default',
  );

  protected providerName(providerId: string): string {
    return this.page.providers().find((provider) => provider.providerId === providerId)?.providerName ?? providerId;
  }

  protected providerIsOff(providerId: string): boolean {
    const provider = this.page.providers().find((candidate) => candidate.providerId === providerId);
    return provider !== undefined && !provider.isEnabled;
  }

  protected stateTitleKey(model: LlmModel): string {
    if (!model.isEnabled) return STATE_OFF_KEY;
    return this.providerIsOff(model.providerId) ? STATE_ON_PROVIDER_OFF_KEY : STATE_ON_KEY;
  }

  protected switchBlocked(model: LlmModel): boolean {
    return model.isDefault && model.isEnabled;
  }

  protected switchLabelKey(model: LlmModel): string {
    if (this.switchBlocked(model)) return SWITCH_OFF_BLOCKED_KEY;
    return model.isEnabled ? SWITCH_OFF_KEY : SWITCH_ON_KEY;
  }

  protected switchModel(model: LlmModel): void {
    if (this.switchBlocked(model) || !this.begin(model)) return;
    this.finish(this.page.setModelEnabled(model.modelId, !model.isEnabled));
  }

  protected sync(): void {
    if (this.syncing()) return;
    this.actionErrorKey.set(null);
    this.page
      .syncModels()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((outcome) => this.showOutcome(outcome));
  }

  protected add(): void {
    this.actionErrorKey.set(null);
    openGuardedDialog(this.modal, ModelAddDialogComponent, { injector: this.injector, titleId: ADD_DIALOG_TITLE_ID });
  }

  protected makeDefault(model: LlmModel): void {
    if (!this.begin(model)) return;
    this.page
      .setDefaultModel(model.modelId)
      .pipe(finalize(() => this.busyModelId.set(null)))
      .subscribe((key) => {
        this.actionErrorKey.set(key);
        if (key === null) this.channelGuide.offerAfterAiStep();
      });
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

  private showOutcome(outcome: ModelSyncOutcome): void {
    if (outcome.sessionEnded) return;
    if (outcome.result) {
      this.showResult(outcome.result);
      return;
    }
    this.actionErrorKey.set(outcome.errorKey);
    afterNextRender(() => this.focusSyncButton(), { injector: this.injector });
  }

  private showResult(result: ModelSyncResult): void {
    const dialog = openGuardedDialog(this.modal, ModelSyncResultDialogComponent, {
      injector: this.injector,
      titleId: SYNC_DIALOG_TITLE_ID,
      size: LARGE_DIALOG,
      configure: (shown) => shown.configure(result),
    });
    const closed = (): void => {
      this.focusSyncButton();
      this.channelGuide.offerAfterAiStep();
    };
    dialog.result.then(closed, closed);
  }

  private focusSyncButton(): void {
    this.syncButton()?.nativeElement.focus();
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
