// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Footer with the links to the imprint page, the privacy page and the source code of the running version (AGPL-3.0).
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { BUILD_INFO_VALUE } from '../../../../build-info';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { SOURCE_CODE_URL } from '../../../domain/constants/source-code.constants';
import { toSourceCodeUrl } from '../../../domain/helpers/source-code-url.helper';

@Component({
  selector: 'app-footer',
  imports: [TranslateModule, RouterLink],
  templateUrl: './footer.component.html',
  styleUrl: './footer.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FooterComponent {
  readonly imprintPath = `/${AppPaths.IMPRINT}`;
  readonly privacyPath = `/${AppPaths.PRIVACY}`;
  readonly sourceCodeUrl = toSourceCodeUrl(SOURCE_CODE_URL, BUILD_INFO_VALUE);
}
