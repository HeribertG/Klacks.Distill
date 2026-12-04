// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Licence page, open without a session: names the licence of Klacks Distill, links the source code of the running version
 * (AGPL-3.0 section 13), the full licence text and the licences of the components used (a dialog).
 */
import { ChangeDetectionStrategy, Component, inject, Injector } from '@angular/core';
import { RouterLink } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { BUILD_INFO_VALUE } from '../../../../build-info';
import {
  LICENCE_FULL_TEXT_URL,
  LICENCE_NAME,
  SOURCE_CODE_URL,
} from '../../../domain/constants/source-code.constants';
import { toSourceCodeUrl } from '../../../domain/helpers/source-code-url.helper';
import { openThirdPartyLicences } from '../../shared/third-party-licences-dialog/open-third-party-licences.helper';

@Component({
  selector: 'app-licence',
  imports: [TranslateModule, RouterLink],
  templateUrl: './licence.component.html',
  styleUrl: './licence.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LicenceComponent {
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);

  readonly licence = LICENCE_NAME;
  readonly sourceCodeUrl = toSourceCodeUrl(SOURCE_CODE_URL, BUILD_INFO_VALUE);
  readonly fullTextUrl = LICENCE_FULL_TEXT_URL;

  openThirdPartyLicences(): void {
    openThirdPartyLicences(this.modal, this.injector);
  }
}
