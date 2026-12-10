// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Loads one value for a page service: a newer request cancels an older one, so a slow answer never overwrites a newer
 * one, and a failure becomes an i18n key instead of an exception; the last good value stays. A 401 gives no text: the
 * session interceptor opens the sign-in page. Owned by a page service, so the data ends with the page; it hands out only
 * read-only signals. refresh asks again quietly (a poll, a window that got the focus back): it does not mark the resource as
 * loading, it is skipped while a load runs, and once a value arrived its failure keeps that value and the last error text, so a
 * passing network problem does not flash an error.
 * @param fetch - Asks the API for the value
 * @param initial - The value before the first answer
 * @param destroyRef - Ends the resource with the page service that owns it
 * @param value - The value of the last good answer
 * @param loading - True while a request is open
 * @param errorKey - i18n key of the error text of the last request; null when it worked or the session ended
 * @param answered - True once a request worked, so the value is no longer only the initial one
 */
import { DestroyRef, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { map, Observable, Subject, switchMap } from 'rxjs';
import { LoadAnswer } from './load-answer.type';
import { errorKeyOfLoad, toLoadAnswer } from './load-answer.helper';

export class LoadedResource<TValue> {
  private readonly requests = new Subject<boolean>();
  private readonly current;
  private readonly busy = signal(false);
  private readonly error = signal<string | null>(null);
  private readonly ok = signal(false);

  readonly value;
  readonly loading = this.busy.asReadonly();
  readonly errorKey = this.error.asReadonly();
  readonly answered = this.ok.asReadonly();

  constructor(
    private readonly fetch: () => Observable<TValue>,
    initial: TValue,
    destroyRef: DestroyRef,
  ) {
    this.current = signal(initial);
    this.value = this.current.asReadonly();
    this.requests
      .pipe(
        switchMap((quiet) => toLoadAnswer(this.fetch()).pipe(map((answer) => ({ answer, quiet })))),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe(({ answer, quiet }) => this.accept(answer, quiet));
  }

  load(): void {
    this.busy.set(true);
    this.requests.next(false);
  }

  refresh(): void {
    if (!this.busy()) this.requests.next(true);
  }

  private accept(answer: LoadAnswer<TValue>, quiet: boolean): void {
    this.busy.set(false);
    if (!quiet || answer.ok || !this.ok()) this.error.set(errorKeyOfLoad(answer));
    if (answer.ok) {
      this.current.set(answer.value);
      this.ok.set(true);
    }
  }
}
