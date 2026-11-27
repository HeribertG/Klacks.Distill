// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Anbieter" of the AI settings page: the AI providers with their address, whether a key is stored (the key itself
 * is never shown) and whether they are switched on, with one sentence about what a cloud provider receives. Each row
 * opens the edit dialog, which shares the page service through the injector of this card.
 */
import { ChangeDetectionStrategy, Component, inject, Injector } from '@angular/core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { LlmProvider } from '../../../../domain/models/llm/llm-provider.interface';
import { ProviderEditDialogComponent } from './provider-edit-dialog/provider-edit-dialog.component';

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
    const dialog = this.modal.open(ProviderEditDialogComponent, {
      injector: this.injector,
      ariaLabelledBy: 'provider-edit-title',
    });
    (dialog.componentInstance as ProviderEditDialogComponent).configure(provider);
  }
}
