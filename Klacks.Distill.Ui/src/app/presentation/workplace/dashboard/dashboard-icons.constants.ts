// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  faCalendarDays,
  faChartColumn,
  faCheck,
  faChevronRight,
  faEnvelope,
  faExclamation,
  faEye,
  faFileLines,
  faInbox,
  faMinus,
  faRotate,
  faTriangleExclamation,
  IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { StatusDot } from '../../../application/dashboard/status-dot.type';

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

export const STATUS_DOT_ICONS: Readonly<Record<StatusDot, IconDefinition>> = {
  ok: faCheck,
  warning: faExclamation,
  danger: faExclamation,
  off: faMinus,
};

export const DASHBOARD_ICON_SIZES = {
  topNoteAccount: 26,
  accountTile: 52,
} as const;
