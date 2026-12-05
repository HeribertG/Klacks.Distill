// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Imprint page, open without a session: names the publisher of Klacks Distill and the licence, with links to the source code of
 * the running version, the licence page and the licences of the components used.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { BUILD_INFO_VALUE } from '../../../../build-info';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { LICENCE_NAME, SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';
import { toSourceCodeUrl } from '../../../domain/helpers/source-code-url.helper';

@Component({
  selector: 'app-imprint',
  imports: [TranslateModule, RouterLink],
  templateUrl: './imprint.component.html',
  styleUrl: './imprint.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ImprintComponent {
  readonly licence = LICENCE_NAME;
  readonly sourceCodeUrl = toSourceCodeUrl(SOURCE_CODE_URL, BUILD_INFO_VALUE);
  readonly licencePath = `/${AppPaths.LICENCE}`;
  readonly thirdPartyPath = `/${AppPaths.THIRD_PARTY_LICENCES}`;
}
