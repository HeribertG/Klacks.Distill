// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faExclamation, faMinus, IconDefinition } from '@fortawesome/free-solid-svg-icons';
import { StatusDot } from '../../../application/shared/status-dot.type';

export const STATUS_DOT_ICONS: Readonly<Record<StatusDot, IconDefinition>> = {
  ok: faCheck,
  warning: faExclamation,
  danger: faExclamation,
  off: faMinus,
};
