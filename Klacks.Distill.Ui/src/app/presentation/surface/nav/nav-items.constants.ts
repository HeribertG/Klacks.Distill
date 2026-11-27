// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { IconAddressBookComponent } from '../../icons/icon-address-book.component';
import { IconNotesComponent } from '../../icons/icon-notes.component';
import { IconTrayComponent } from '../../icons/icon-tray.component';
import { IconRefreshComponent } from '../../icons/icon-refresh.component';
import { IconSettingComponent } from '../../icons/icon-setting.component';
import { IconUserComponent } from '../../icons/icon-user.component';
import { NavItem } from './nav-item.interface';

export const NAV_ITEMS: readonly NavItem[] = [
  { id: 'notes', path: AppPaths.NOTES, labelKey: 'nav.notes', icon: IconNotesComponent },
  { id: 'mailboxes', path: AppPaths.MAILBOXES, labelKey: 'nav.mailboxes', icon: IconAddressBookComponent },
  { id: 'messages', path: AppPaths.MESSAGES, labelKey: 'nav.messages', icon: IconTrayComponent },
  { id: 'run', path: AppPaths.RUN, labelKey: 'nav.run', icon: IconRefreshComponent },
];

export const NAV_BOTTOM_ITEMS: readonly NavItem[] = [
  { id: 'profile', path: AppPaths.PROFILE, labelKey: 'nav.profile', icon: IconUserComponent },
  { id: 'ai-settings', path: AppPaths.AI_SETTINGS, labelKey: 'nav.ai-settings', icon: IconSettingComponent },
];
