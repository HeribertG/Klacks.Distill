// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { IconDefinition } from '@fortawesome/free-solid-svg-icons';

export interface NavItem {
  readonly id: string;
  readonly path: string;
  readonly labelKey: string;
  readonly icon: IconDefinition;
}
