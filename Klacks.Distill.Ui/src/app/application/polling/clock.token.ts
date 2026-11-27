// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The current time in milliseconds since 1970 (UTC). Specs replace it to test expiry without waiting.
 */
import { InjectionToken } from '@angular/core';

export const CLOCK = new InjectionToken<() => number>('CLOCK', { providedIn: 'root', factory: () => () => Date.now() });
