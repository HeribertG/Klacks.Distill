// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The timer that limits how long one request may stay unanswered (an observable that emits once after the given time). It is a
 * token of its own, apart from WAIT, so a spec can replace the limit (and run it out by hand) without touching the poll ticks.
 * @param milliseconds - How long the request may take
 */
import { InjectionToken } from '@angular/core';
import { map, timer } from 'rxjs';
import { WaitFn } from './wait.token';

export const REQUEST_TIME_LIMIT = new InjectionToken<WaitFn>('REQUEST_TIME_LIMIT', {
  providedIn: 'root',
  factory: () => (milliseconds: number) => timer(milliseconds).pipe(map(() => undefined)),
});
