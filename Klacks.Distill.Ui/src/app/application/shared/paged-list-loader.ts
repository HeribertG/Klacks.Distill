// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Loads one paged list for a page service: a newer request replaces an older one, so a slow answer never overwrites a
 * newer one, and a failure becomes an i18n key instead of an exception. A 401 gives no text: the session interceptor
 * opens the sign-in page. Created and owned by a page service, so the data ends with the page; it hands out only
 * read-only signals.
 * @param fetch - Asks the API for the list of a query
 * @param destroyRef - Ends the loader with the page service that owns it
 * @param result - The page the API returned last; null before the first answer
 * @param loading - True while a request is open
 * @param errorKey - i18n key of the error text of the last request; null when it worked or the session ended
 */
import { DestroyRef, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, Subject, switchMap } from 'rxjs';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { errorKeyOfLoad, toLoadAnswer } from './load-answer.helper';
import { LoadAnswer } from './load-answer.type';

export class PagedListLoader<TQuery, TItem> {
  private readonly requests = new Subject<TQuery>();
  private readonly current = signal<PagedList<TItem> | null>(null);
  private readonly busy = signal(false);
  private readonly error = signal<string | null>(null);

  readonly result = this.current.asReadonly();
  readonly loading = this.busy.asReadonly();
  readonly errorKey = this.error.asReadonly();

  constructor(
    private readonly fetch: (query: TQuery) => Observable<PagedList<TItem>>,
    destroyRef: DestroyRef,
  ) {
    this.requests
      .pipe(
        switchMap((query) => toLoadAnswer(this.fetch(query))),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe((answer) => this.accept(answer));
  }

  load(query: TQuery): void {
    this.busy.set(true);
    this.requests.next(query);
  }

  private accept(answer: LoadAnswer<PagedList<TItem>>): void {
    this.busy.set(false);
    this.error.set(errorKeyOfLoad(answer));
    if (answer.ok) this.current.set(answer.value);
  }
}
