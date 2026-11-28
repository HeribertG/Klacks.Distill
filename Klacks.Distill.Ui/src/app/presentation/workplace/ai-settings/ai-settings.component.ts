// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The section "KI" of the settings page: what the AI provider receives, a notice when the default model cannot write notes, and
 * the three cards: the AI providers (address, key, on/off), the models (add, delete, choose the default) and the general
 * settings (language of the notes, daily token budget). The page service loads the three lists when the section opens and is
 * shared by the three cards and their dialogs; it ends with the section.
 * @param loaded - Emits once, when the first load of the three lists has ended (answered or failed), so the page can scroll again after the cards have grown
 */
import { ChangeDetectionStrategy, Component, effect, inject, OnInit, output } from '@angular/core';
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
  readonly loaded = output<void>();

  constructor() {
    let seenLoading = false;
    let announced = false;
    effect(() => {
      const loading = this.page.loading();
      if (loading) {
        seenLoading = true;
      } else if (seenLoading && !announced) {
        announced = true;
        this.loaded.emit();
      }
    });
  }

  ngOnInit(): void {
    this.page.load();
  }
}
