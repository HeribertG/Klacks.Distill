// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The owner's profile picture as a round image, or the user icon while there is no picture (or while the picture cannot be
 * loaded: a failed load shows the icon until the address changes). It is the icon of the profile link in the nav rail
 * (hence the selected input of every nav icon) and the preview on the profile page. Without a picture it takes no more room
 * than the user icon.
 * @param selected - True while the profile page is open: the picture gets a ring in the selection colour, the icon is painted in it
 * @param size - Width and height of the round picture in pixels
 * @param iconSize - Width and height of the user icon shown without a picture
 * @param alt - Text alternative of the picture; empty where the picture only decorates a link that has its own name
 */
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { ProfilePictureService } from '../../../application/profile/profile-picture.service';
import { PROFILE_PICTURE_NAV_ICON_PIXELS, PROFILE_PICTURE_NAV_PIXELS } from '../../../domain/constants/profile-picture.constants';
import { IconUserComponent } from '../../icons/icon-user.component';
import { NavIcon } from '../../icons/nav-icon.interface';

@Component({
  selector: 'app-profile-avatar',
  imports: [IconUserComponent],
  templateUrl: './profile-avatar.component.html',
  styleUrl: './profile-avatar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileAvatarComponent implements NavIcon {
  private readonly picture = inject(ProfilePictureService);
  private readonly failedUrl = signal<string | null>(null);

  readonly selected = input(false);
  readonly size = input(PROFILE_PICTURE_NAV_PIXELS);
  readonly iconSize = input(PROFILE_PICTURE_NAV_ICON_PIXELS);
  readonly alt = input('');
  readonly source = computed(() => {
    const url = this.picture.url();
    return url !== null && url !== this.failedUrl() ? url : null;
  });

  onLoadFailed(url: string): void {
    this.failedUrl.set(url);
  }
}
