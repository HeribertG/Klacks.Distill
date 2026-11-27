// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A visually hidden, read-only user name field with a fixed value, placed before a password field so password managers
 * can store and fill the single owner password. It is out of reach for the keyboard and for screen readers, has no
 * binding and is never sent to the API.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { OWNER_USERNAME } from '../../../domain/constants/owner-username.constants';

@Component({
  selector: 'app-username-hint',
  templateUrl: './username-hint.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UsernameHintComponent {
  protected readonly username = OWNER_USERNAME;
}
