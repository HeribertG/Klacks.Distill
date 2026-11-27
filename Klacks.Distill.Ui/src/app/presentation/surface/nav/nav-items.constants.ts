// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faBoxArchive, faNoteSticky } from '@fortawesome/free-solid-svg-icons';
import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { NavItem } from './nav-item.interface';

export const NAV_ITEMS: readonly NavItem[] = [
  { id: 'notes', path: AppPaths.NOTES, labelKey: 'nav.notes', icon: faNoteSticky },
  { id: 'messages', path: AppPaths.MESSAGES, labelKey: 'nav.messages', icon: faBoxArchive },
];
