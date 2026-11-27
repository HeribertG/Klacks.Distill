// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faBoxArchive, faInbox, faNoteSticky, faPlay, faRobot, faUser } from '@fortawesome/free-solid-svg-icons';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { NavItem } from './nav-item.interface';

export const NAV_ITEMS: readonly NavItem[] = [
  { id: 'notes', path: AppPaths.NOTES, labelKey: 'nav.notes', icon: faNoteSticky },
  { id: 'mailboxes', path: AppPaths.MAILBOXES, labelKey: 'nav.mailboxes', icon: faInbox },
  { id: 'messages', path: AppPaths.MESSAGES, labelKey: 'nav.messages', icon: faBoxArchive },
  { id: 'ai-settings', path: AppPaths.AI_SETTINGS, labelKey: 'nav.ai-settings', icon: faRobot },
  { id: 'run', path: AppPaths.RUN, labelKey: 'nav.run', icon: faPlay },
];

export const NAV_BOTTOM_ITEMS: readonly NavItem[] = [
  { id: 'profile', path: AppPaths.PROFILE, labelKey: 'nav.profile', icon: faUser },
];
