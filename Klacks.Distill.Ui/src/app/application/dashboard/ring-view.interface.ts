// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RingTone } from '../../domain/models/dashboard/ring-tone.type';

export interface RingView {
  readonly fraction: number;
  readonly tone: RingTone;
  readonly valueKey: string;
  readonly labelKey: string | null;
  readonly descriptionKey: string;
  readonly params: Readonly<Record<string, number>>;
  readonly spinning: boolean;
}
