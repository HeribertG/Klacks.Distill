// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One short line that says Distill cannot write notes at the moment, with a link to the AI settings, shown only when the
 * page's NoteWritingReadinessService found a problem with the default model. The page provides that service and decides
 * when to check.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { NoteWritingReadinessService } from '../../../application/ai-settings/note-writing-readiness.service';
import { AppPaths } from '../../../domain/constants/app-paths.constants';

@Component({
  selector: 'app-note-writing-hint',
  imports: [TranslateModule, RouterLink],
  templateUrl: './note-writing-hint.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NoteWritingHintComponent {
  protected readonly readiness = inject(NoteWritingReadinessService);
  protected readonly aiSettingsLink = `/${AppPaths.AI_SETTINGS}`;
}
