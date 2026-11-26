// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Test double of the WAIT token: records every requested wait and lets the spec end the oldest one.
 */
import { Observable, Subject } from 'rxjs';
import { WaitFn } from '../application/polling/wait.token';

export class ManualWait {
  readonly requested: number[] = [];
  private readonly pending: Subject<void>[] = [];

  readonly wait: WaitFn = (milliseconds: number): Observable<void> => {
    const subject = new Subject<void>();
    this.requested.push(milliseconds);
    this.pending.push(subject);
    return subject.asObservable();
  };

  get pendingCount(): number {
    return this.pending.filter((subject) => subject.observed).length;
  }

  elapse(): void {
    const next = this.pending.find((subject) => subject.observed);
    if (!next) throw new Error('No wait is pending.');
    next.next();
    next.complete();
  }
}
