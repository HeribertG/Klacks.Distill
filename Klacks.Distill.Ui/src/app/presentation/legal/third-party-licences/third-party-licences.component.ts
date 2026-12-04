// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Page "Licences of the components used", open without a session, in the card look of the licence page: one switch each for
 * the web interface, the server and the helper programs for linked devices. The text of the chosen part is read when it is
 * first shown and put into the page by interpolation only, never as markup.
 * @param section - The part that is shown
 * @param state - Loading, the text, or failed
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { ThirdPartyLicencesService } from '../../../application/licences/third-party-licences.service';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { THIRD_PARTY_LICENCE_SECTIONS } from '../../../domain/constants/third-party-licences.constants';
import { ThirdPartyLicenceSection } from '../../../domain/models/licences/third-party-licence-section.type';
import { SECTION_HINT_KEYS, SECTION_LABEL_KEYS } from './third-party-licences.constants';
import { LicenceTextState } from './licence-text-state.type';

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
  readonly sections = THIRD_PARTY_LICENCE_SECTIONS;
  readonly labelKeys = SECTION_LABEL_KEYS;
  readonly hintKeys = SECTION_HINT_KEYS;
  readonly section = signal<ThirdPartyLicenceSection>(THIRD_PARTY_LICENCE_SECTIONS[0]);
  readonly state = signal<LicenceTextState>({ kind: 'loading' });

  ngOnInit(): void {
    this.show(this.section());
  }

  show(section: ThirdPartyLicenceSection): void {
    this.section.set(section);
    this.state.set({ kind: 'loading' });
    this.licences
      .text(section)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (text) => {
          if (this.section() === section) this.state.set({ kind: 'loaded', text });
        },
        error: () => {
          if (this.section() === section) this.state.set({ kind: 'failed' });
        },
      });
  }
}
