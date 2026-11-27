// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';

export const RELOAD_AFTER_STATUSES: readonly number[] = [HttpStatus.NOT_FOUND, HttpStatus.CONFLICT];
