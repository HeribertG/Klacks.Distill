// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Modell-Abgleich" of the AI settings: the newest rows of the log of the model update, one row per provider and update
 * that newly stored, failed or switched off at least one model. A row shows when, which provider and three counts (new models
 * switched on, models stored but switched off because their test failed, models switched off because the provider no longer
 * lists them), each as an icon with the number and a text for tooltip and screen reader. A row is a button
 * (aria-expanded, aria-controls) that opens the detail: the model names of the three counts and the test calls, each with
 * passed or failed in words, the category of a failure in plain words and the time it took. The log loads when the section
 * opens and again after every update; a failure to load shows its own text with a command to load again. The card says
 * what a row is, how many rows it shows and Distill keeps, and that the update only switches off models it created itself.
 * @param expandedIds - The ids of the rows whose detail is open
 */
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { errorKindTextKey } from '../../../../application/ai-settings/model-sync-text-keys.helper';
import { LanguageService } from '../../../../application/preferences/language.service';
import { AiSettingsLimits } from '../../../../domain/constants/ai-settings-limits.constants';
import { formatMilliseconds } from '../../../../domain/helpers/duration-format.helper';
import { TimestampPipe } from '../../../shared/pipes/timestamp.pipe';
import { SYNC_LOG_ICONS } from './sync-log-icons.constants';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const DETAIL_ID_PREFIX = 'sync-log-detail-';

@Component({
  selector: 'app-sync-log-card',
  imports: [TranslateModule, FaIconComponent, TimestampPipe, ExplanationComponent],
  templateUrl: './sync-log-card.component.html',
  styleUrl: './sync-log-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SyncLogCardComponent {
  protected readonly page = inject(AiSettingsPageService);
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = SYNC_LOG_ICONS;
  protected readonly errorKindKey = errorKindTextKey;
  protected readonly hintParams = { shown: AiSettingsLimits.SYNC_LOG_LIMIT, kept: AiSettingsLimits.SYNC_LOG_KEPT };

  protected readonly expandedIds = signal<ReadonlySet<string>>(new Set());

  protected isExpanded(id: string): boolean {
    return this.expandedIds().has(id);
  }

  protected detailId(id: string): string {
    return `${DETAIL_ID_PREFIX}${id}`;
  }

  protected duration(milliseconds: number): string {
    return formatMilliseconds(milliseconds, this.language());
  }

  protected toggle(id: string): void {
    const next = new Set(this.expandedIds());
    if (!next.delete(id)) next.add(id);
    this.expandedIds.set(next);
  }

  protected reload(): void {
    this.page.loadSyncLog();
  }
}
