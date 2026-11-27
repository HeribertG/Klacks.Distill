// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Loads one paged list for a page service: a newer request replaces an older one, so a slow answer never overwrites a
 * newer one, and a failure becomes an i18n key instead of an exception. Created and owned by a page service, so the data
 * ends with the page.
 * @param fetch - Asks the API for the list of a query
 * @param destroyRef - Ends the loader with the page service that owns it
 * @param result - The page the API returned last; null before the first answer
 * @param loading - True while a request is open
 * @param errorKey - i18n key of the error text of the last request; null when it worked
 */
import { DestroyRef, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, map, Observable, of, Subject, switchMap } from 'rxjs';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { statusOf } from '../../domain/helpers/http-status.helper';
import { PagedList } from '../../domain/models/shared/paged-list.interface';

type ListAnswer<TItem> =
  | { readonly ok: true; readonly page: PagedList<TItem> }
  | { readonly ok: false; readonly status: number };

export class PagedListLoader<TQuery, TItem> {
  private readonly requests = new Subject<TQuery>();

  readonly result = signal<PagedList<TItem> | null>(null);
  readonly loading = signal(false);
  readonly errorKey = signal<string | null>(null);

  constructor(
    private readonly fetch: (query: TQuery) => Observable<PagedList<TItem>>,
    destroyRef: DestroyRef,
  ) {
    this.requests
      .pipe(
        switchMap((query) => this.answerOf(query)),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe((answer) => this.accept(answer));
  }

  load(query: TQuery): void {
    this.loading.set(true);
    this.requests.next(query);
  }

  private answerOf(query: TQuery): Observable<ListAnswer<TItem>> {
    return this.fetch(query).pipe(
      map((page): ListAnswer<TItem> => ({ ok: true, page })),
      catchError((error: unknown) => of<ListAnswer<TItem>>({ ok: false, status: statusOf(error) })),
    );
  }

  private accept(answer: ListAnswer<TItem>): void {
    this.loading.set(false);
    if (answer.ok) {
      this.errorKey.set(null);
      this.result.set(answer.page);
      return;
    }
    this.errorKey.set(errorKeyFor(answer.status, {}));
  }
}
