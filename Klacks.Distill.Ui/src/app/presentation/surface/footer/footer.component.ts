// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Footer with the licence name (a link to the licence page) and the links to the source code of the running version and to
 * the licences of the components used.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { BUILD_INFO_VALUE } from '../../../../build-info';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { LICENCE_NAME, SOURCE_CODE_URL, THIRD_PARTY_LICENCES_PATH } from '../../../domain/constants/source-code.constants';
import { toSourceCodeUrl } from '../../../domain/helpers/source-code-url.helper';

@Component({
  selector: 'app-footer',
  imports: [TranslateModule, RouterLink],
  templateUrl: './footer.component.html',
  styleUrl: './footer.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FooterComponent {
  readonly licencePath = `/${AppPaths.LICENCE}`;
  readonly sourceCodeUrl = toSourceCodeUrl(SOURCE_CODE_URL, BUILD_INFO_VALUE);
  readonly licence = LICENCE_NAME;
  readonly thirdPartyPath = THIRD_PARTY_LICENCES_PATH;
}
