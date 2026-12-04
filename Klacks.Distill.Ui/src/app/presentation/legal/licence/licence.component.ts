// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Licence page, open without a session: names the licence of Klacks Distill, links the source code of the running version
 * (AGPL-3.0 section 13), the full licence text and the licences of the components used (a page).
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { BUILD_INFO_VALUE } from '../../../../build-info';
import {
  LICENCE_FULL_TEXT_URL,
  LICENCE_NAME,
  SOURCE_CODE_URL,
} from '../../../domain/constants/source-code.constants';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { toSourceCodeUrl } from '../../../domain/helpers/source-code-url.helper';

@Component({
  selector: 'app-licence',
  imports: [TranslateModule, RouterLink],
  templateUrl: './licence.component.html',
  styleUrl: './licence.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LicenceComponent {
  readonly licence = LICENCE_NAME;
  readonly sourceCodeUrl = toSourceCodeUrl(SOURCE_CODE_URL, BUILD_INFO_VALUE);
  readonly fullTextUrl = LICENCE_FULL_TEXT_URL;
  readonly thirdPartyPath = `/${AppPaths.THIRD_PARTY_LICENCES}`;
}
