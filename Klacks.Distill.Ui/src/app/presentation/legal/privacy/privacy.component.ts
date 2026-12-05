// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Privacy page, open without a session: describes which data Klacks Distill processes, where it goes and how long it is kept,
 * and links the imprint for the contact details of the operator.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { AppPaths } from '../../../domain/constants/app-paths.constants';

@Component({
  selector: 'app-privacy',
  imports: [TranslateModule, RouterLink],
  templateUrl: './privacy.component.html',
  styleUrl: './privacy.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PrivacyComponent {
  readonly imprintPath = `/${AppPaths.IMPRINT}`;
}
