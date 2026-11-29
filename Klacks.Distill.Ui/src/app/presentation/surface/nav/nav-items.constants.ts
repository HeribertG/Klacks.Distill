// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { IconNotesComponent } from '../../icons/icon-notes.component';
import { IconTrayComponent } from '../../icons/icon-tray.component';
import { IconRefreshComponent } from '../../icons/icon-refresh.component';
import { IconSettingComponent } from '../../icons/icon-setting.component';
import { ProfileAvatarComponent } from '../../shared/profile-avatar/profile-avatar.component';
import { NavItem } from './nav-item.interface';

export const NAV_ITEMS: readonly NavItem[] = [
  { id: 'notes', path: AppPaths.NOTES, labelKey: 'nav.notes', icon: IconNotesComponent },
  { id: 'messages', path: AppPaths.MESSAGES, labelKey: 'nav.messages', icon: IconTrayComponent },
  { id: 'run', path: AppPaths.RUN, labelKey: 'nav.run', icon: IconRefreshComponent },
];

export const NAV_BOTTOM_ITEMS: readonly NavItem[] = [
  { id: 'profile', path: AppPaths.PROFILE, labelKey: 'nav.profile', icon: ProfileAvatarComponent },
  { id: 'settings', path: AppPaths.SETTINGS, labelKey: 'nav.settings', icon: IconSettingComponent },
];
