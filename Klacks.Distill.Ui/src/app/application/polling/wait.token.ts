// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one way the app waits between two polls: a function that emits once after the given milliseconds. Specs replace it
 * with a manual double, so no spec needs fake timers.
 */
import { InjectionToken } from '@angular/core';
import { map, Observable, timer } from 'rxjs';

export type WaitFn = (milliseconds: number) => Observable<void>;

export const WAIT = new InjectionToken<WaitFn>('WAIT', {
  providedIn: 'root',
  factory: () => (milliseconds: number) => timer(milliseconds).pipe(map(() => undefined)),
});
