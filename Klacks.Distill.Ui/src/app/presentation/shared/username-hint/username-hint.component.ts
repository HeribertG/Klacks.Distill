// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A visually hidden, read-only user name field, placed before a password field so password managers know which account the
 * field belongs to. The sign-in forms keep the default (the owner), which lets a password manager store and fill the single
 * owner password; a form with a secret of another purpose (a mailbox password, an API key) passes its own identity, so the
 * password manager never mixes it up with the owner password. It is out of reach for the keyboard and for screen readers,
 * has no binding and is never sent to the API.
 * @param username - The identity shown to the password manager; the owner by default
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { OWNER_USERNAME } from '../../../domain/constants/owner-username.constants';

@Component({
  selector: 'app-username-hint',
  templateUrl: './username-hint.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UsernameHintComponent {
  readonly username = input<string>(OWNER_USERNAME);
}
