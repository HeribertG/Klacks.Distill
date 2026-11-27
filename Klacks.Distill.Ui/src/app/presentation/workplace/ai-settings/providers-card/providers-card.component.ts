// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Anbieter" of the AI settings page: the AI providers with their address, whether a key is stored (the key itself
 * is never shown) and whether they are switched on, with one sentence about what a cloud provider receives. Each row
 * opens the edit dialog, which shares the page service through the injector of this card. While the dialog saves, it
 * cannot be closed (Esc, backdrop), except when the session has ended; it closes when the page ends.
 */
import { ChangeDetectionStrategy, Component, inject, Injector } from '@angular/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { LlmProvider } from '../../../../domain/models/llm/llm-provider.interface';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { ProviderEditDialogComponent } from './provider-edit-dialog/provider-edit-dialog.component';

const DIALOG_TITLE_ID = 'provider-edit-title';

@Component({
  selector: 'app-providers-card',
  imports: [TranslateModule],
  templateUrl: './providers-card.component.html',
  styleUrl: './providers-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProvidersCardComponent {
  protected readonly page = inject(AiSettingsPageService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);

  protected edit(provider: LlmProvider): void {
    openGuardedDialog(this.modal, ProviderEditDialogComponent, {
      injector: this.injector,
      titleId: DIALOG_TITLE_ID,
      configure: (dialog) => dialog.configure(provider),
    });
  }
}
