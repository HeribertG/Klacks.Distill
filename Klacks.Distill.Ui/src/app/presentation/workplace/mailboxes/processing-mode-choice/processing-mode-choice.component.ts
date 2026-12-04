// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The choice of what Distill does with the messages of a chat account: two radio buttons ("summarise with AI", "only
 * notify"), each with one honest sentence about what goes to the AI provider, and the preview switch with what it does
 * (with it on, a note written without AI shows the first 280 characters of the message, which are then stored in Distill;
 * shown in both modes). When this kind of account may never use AI, no mode is offered at all (not even disabled), one
 * sentence says why (noAiReasonKey), and only the preview switch is shown.
 * @param mode - Two-way bound processing mode
 * @param previewEnabled - Two-way bound preview switch
 * @param aiAllowed - False when this kind of account may never use AI
 * @param idPrefix - Prefix of the element ids, unique within the dialog
 * @param disabled - True while the dialog saves
 * @param noAiReasonKey - i18n key of the sentence that says why there is no AI
 * @param previewHintKey - i18n key of the preview hint
 * @param distillHintKey - i18n key of the sentence under "summarise with AI" (what this kind of account sends to the AI provider)
 */
import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { DISTILL_MODE, NOTIFY_ONLY_MODE } from '../../../../domain/constants/source-kinds.constants';
import { SourceProcessingMode } from '../../../../domain/models/mailboxes/source-processing-mode.type';
import { AI_NOT_ALLOWED_KEY, DISTILL_HINT_KEY, PREVIEW_HINT_KEY } from '../processing-mode-text-keys.constants';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

@Component({
  selector: 'app-processing-mode-choice',
  imports: [TranslateModule, ExplanationComponent],
  templateUrl: './processing-mode-choice.component.html',
  styleUrl: './processing-mode-choice.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProcessingModeChoiceComponent {
  readonly mode = model.required<SourceProcessingMode>();
  readonly previewEnabled = model.required<boolean>();
  readonly aiAllowed = input(true);
  readonly idPrefix = input.required<string>();
  readonly disabled = input(false);
  readonly noAiReasonKey = input(AI_NOT_ALLOWED_KEY);
  readonly previewHintKey = input(PREVIEW_HINT_KEY);
  readonly distillHintKey = input(DISTILL_HINT_KEY);

  protected readonly distillMode = DISTILL_MODE;
  protected readonly notifyOnlyMode = NOTIFY_ONLY_MODE;

  protected choose(mode: SourceProcessingMode): void {
    this.mode.set(mode);
  }

  protected setPreview(value: boolean): void {
    this.previewEnabled.set(value);
  }
}
