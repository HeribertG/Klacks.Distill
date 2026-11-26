// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Footer with the licence name and the links to the source code and the licences of the components used.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { LICENCE_NAME, SOURCE_CODE_URL, THIRD_PARTY_LICENCES_FILE } from '../../../domain/constants/source-code.constants';

@Component({
  selector: 'app-footer',
  imports: [TranslateModule],
  templateUrl: './footer.component.html',
  styleUrl: './footer.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FooterComponent {
  readonly sourceCodeUrl = SOURCE_CODE_URL;
  readonly licence = LICENCE_NAME;
  readonly thirdPartyFile = THIRD_PARTY_LICENCES_FILE;
}
