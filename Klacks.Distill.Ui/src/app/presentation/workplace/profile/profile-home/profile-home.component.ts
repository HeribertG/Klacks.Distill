// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Profile page of the owner, laid out like the sister product's profile page: the headline and one row of small tiles
 * (it wraps on a narrow window), the personal settings (theme and language), the password change, the authenticator app and recovery
 * codes, the passkeys (internet mode only), the signed-in devices, the sign-in log, the profile picture and the
 * test of the microphone and the speech recognition. Personal data and messengers of the sister page are left out on purpose
 * (single owner account).
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { SessionService } from '../../../../application/session/session.service';
import { ProfilePasskeysComponent } from '../profile-passkeys/profile-passkeys.component';
import { ProfileDevicesComponent } from '../profile-devices/profile-devices.component';
import { ProfilePendingChangesComponent } from '../profile-pending-changes/profile-pending-changes.component';
import { ProfileSignInsComponent } from '../profile-sign-ins/profile-sign-ins.component';
import { ProfileCustomSettingComponent } from '../profile-custom-setting/profile-custom-setting.component';
import { ProfileMicrophoneTestComponent } from '../profile-microphone-test/profile-microphone-test.component';
import { ProfilePasswordComponent } from '../profile-password/profile-password.component';
import { ProfilePictureComponent } from '../profile-picture/profile-picture.component';
import { ProfileSecondFactorComponent } from '../profile-second-factor/profile-second-factor.component';

@Component({
  selector: 'app-profile-home',
  imports: [TranslateModule, ProfileCustomSettingComponent, ProfilePasswordComponent, ProfileSecondFactorComponent, ProfilePasskeysComponent, ProfilePendingChangesComponent, ProfileDevicesComponent, ProfileSignInsComponent, ProfilePictureComponent, ProfileMicrophoneTestComponent],
  templateUrl: './profile-home.component.html',
  styleUrl: './profile-home.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileHomeComponent {
  protected readonly passkeysEnabled = inject(SessionService).passkeysEnabled;
}
