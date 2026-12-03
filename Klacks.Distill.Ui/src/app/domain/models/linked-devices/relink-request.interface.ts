// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LinkMethod } from './link-method.type';

export interface RelinkRequest {
  readonly method: LinkMethod;
  readonly phone?: string;
}
