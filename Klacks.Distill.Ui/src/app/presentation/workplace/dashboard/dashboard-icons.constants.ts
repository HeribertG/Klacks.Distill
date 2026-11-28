// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  faCalendarDays,
  faChartColumn,
  faCheck,
  faChevronRight,
  faEnvelope,
  faEye,
  faFileLines,
  faInbox,
  faRotate,
  faTriangleExclamation,
} from '@fortawesome/free-solid-svg-icons';

export const DASHBOARD_ICONS = {
  notes: faFileLines,
  deadlines: faCalendarDays,
  queue: faInbox,
  chart: faChartColumn,
  importance: faTriangleExclamation,
  accounts: faEnvelope,
  warning: faTriangleExclamation,
  view: faEye,
  seen: faCheck,
  open: faChevronRight,
  refresh: faRotate,
} as const;

export const DASHBOARD_ICON_SIZES = {
  topNoteAccount: 26,
  accountTile: 52,
} as const;
