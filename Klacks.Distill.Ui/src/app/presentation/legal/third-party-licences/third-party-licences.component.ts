// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Page "Licences of the components used", open without a session, written like a document in the card look of the licence
 * page: one numbered section per part (web interface, server, helper programs) with a table of its components (name, version,
 * licence), then the two speech models that Distill installs by itself (with links to the model and to its licence, and the
 * note on the use-based restrictions of the voice), then every distinct licence text once with the components it applies to. Texts are put into the page by
 * interpolation only, never as markup.
 * @param state - Loading, the catalogue, or failed
 * @param speechModels - The speech models with their authors, licences and links
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { ThirdPartyLicencesService } from '../../../application/licences/third-party-licences.service';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { SPEECH_MODEL_LICENCES } from '../../../domain/constants/speech-model-licences.constants';
import { SECTION_HINT_KEYS, SECTION_LABEL_KEYS, USED_BY_SEPARATOR } from './third-party-licences.constants';
import { LicenceCatalogueState } from './licence-catalogue-state.type';

@Component({
  selector: 'app-third-party-licences',
  imports: [TranslateModule, RouterLink],
  templateUrl: './third-party-licences.component.html',
  styleUrl: './third-party-licences.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ThirdPartyLicencesComponent implements OnInit {
  private readonly licences = inject(ThirdPartyLicencesService);
  private readonly destroyRef = inject(DestroyRef);

  readonly licencePath = `/${AppPaths.LICENCE}`;
  readonly labelKeys = SECTION_LABEL_KEYS;
  readonly hintKeys = SECTION_HINT_KEYS;
  readonly usedBySeparator = USED_BY_SEPARATOR;
  readonly speechModels = SPEECH_MODEL_LICENCES;
  readonly state = signal<LicenceCatalogueState>({ kind: 'loading' });

  ngOnInit(): void {
    this.licences
      .catalogue()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (catalogue) => this.state.set({ kind: 'loaded', catalogue }),
        error: () => this.state.set({ kind: 'failed' }),
      });
  }
}
