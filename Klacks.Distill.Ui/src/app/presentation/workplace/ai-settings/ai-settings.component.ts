// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page "KI-Einstellungen": the AI providers (address, key, on/off), the models (add, delete, choose the default)
 * and the general settings (language of the notes, daily token budget). The page service loads the three lists when
 * the page opens and is shared by the three cards and their dialogs; it ends with the page.
 */
import { ChangeDetectionStrategy, Component, inject, OnInit } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { AiSettingsPageService } from '../../../application/ai-settings/ai-settings-page.service';
import { GeneralSettingsCardComponent } from './general-settings-card/general-settings-card.component';
import { ModelsCardComponent } from './models-card/models-card.component';
import { ProvidersCardComponent } from './providers-card/providers-card.component';

@Component({
  selector: 'app-ai-settings',
  imports: [TranslateModule, ProvidersCardComponent, ModelsCardComponent, GeneralSettingsCardComponent],
  providers: [AiSettingsPageService],
  templateUrl: './ai-settings.component.html',
  styleUrl: './ai-settings.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AiSettingsComponent implements OnInit {
  protected readonly page = inject(AiSettingsPageService);

  ngOnInit(): void {
    this.page.load();
  }
}
