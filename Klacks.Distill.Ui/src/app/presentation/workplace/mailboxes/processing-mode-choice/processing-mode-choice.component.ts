// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The choice of what Distill does with the messages of a chat account: two radio buttons ("summarise with AI", "only
 * notify"), each with one honest sentence about what goes to the AI provider, and the preview switch with what it does
 * (with it on, a note written without AI shows the first 280 characters of the message, which are then stored in Distill;
 * shown in both modes). When this kind of account may never use AI, both modes are disabled (it stays on "only notify"),
 * the reason is said, and only the preview switch can change.
 * @param mode - Two-way bound processing mode
 * @param previewEnabled - Two-way bound preview switch
 * @param aiAllowed - False when this kind of account may never use AI
 * @param idPrefix - Prefix of the element ids, unique within the dialog
 * @param disabled - True while the dialog saves
 */
import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { DISTILL_MODE, NOTIFY_ONLY_MODE } from '../../../../domain/constants/source-kinds.constants';
import { SourceProcessingMode } from '../../../../domain/models/mailboxes/source-processing-mode.type';

@Component({
  selector: 'app-processing-mode-choice',
  imports: [TranslateModule],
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

  protected readonly distillMode = DISTILL_MODE;
  protected readonly notifyOnlyMode = NOTIFY_ONLY_MODE;

  protected choose(mode: SourceProcessingMode): void {
    this.mode.set(mode);
  }

  protected setPreview(value: boolean): void {
    this.previewEnabled.set(value);
  }
}
