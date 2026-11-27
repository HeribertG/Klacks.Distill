// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Loads one value for a page service: a newer request cancels an older one, so a slow answer never overwrites a newer
 * one, and a failure becomes an i18n key instead of an exception; the last good value stays. Owned by a page service,
 * so the data ends with the page.
 * @param fetch - Asks the API for the value
 * @param initial - The value before the first answer
 * @param destroyRef - Ends the resource with the page service that owns it
 * @param value - The value of the last good answer
 * @param loading - True while a request is open
 * @param errorKey - i18n key of the error text of the last request; null when it worked
 * @param answered - True once a request worked, so the value is no longer only the initial one
 */
import { DestroyRef, signal, WritableSignal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, map, Observable, of, Subject, switchMap } from 'rxjs';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { statusOf } from '../../domain/helpers/http-status.helper';

type Answer<TValue> = { readonly ok: true; readonly value: TValue } | { readonly ok: false; readonly status: number };

export class LoadedResource<TValue> {
  private readonly requests = new Subject<void>();

  readonly value: WritableSignal<TValue>;
  readonly loading = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly answered = signal(false);

  constructor(
    private readonly fetch: () => Observable<TValue>,
    initial: TValue,
    destroyRef: DestroyRef,
  ) {
    this.value = signal(initial);
    this.requests
      .pipe(
        switchMap(() => this.answer()),
        takeUntilDestroyed(destroyRef),
      )
      .subscribe((answer) => this.accept(answer));
  }

  load(): void {
    this.loading.set(true);
    this.requests.next();
  }

  private answer(): Observable<Answer<TValue>> {
    return this.fetch().pipe(
      map((value): Answer<TValue> => ({ ok: true, value })),
      catchError((error: unknown) => of<Answer<TValue>>({ ok: false, status: statusOf(error) })),
    );
  }

  private accept(answer: Answer<TValue>): void {
    this.loading.set(false);
    if (answer.ok) {
      this.errorKey.set(null);
      this.value.set(answer.value);
      this.answered.set(true);
      return;
    }
    this.errorKey.set(errorKeyFor(answer.status, {}));
  }
}
