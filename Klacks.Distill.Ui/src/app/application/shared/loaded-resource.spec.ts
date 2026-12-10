// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Observable, of, Subject, throwError } from 'rxjs';
import { LoadedResource } from './loaded-resource';

describe('LoadedResource', () => {
  let answers: Observable<number>[];
  let resource: LoadedResource<number>;

  const failure = (): Observable<number> => throwError(() => new HttpErrorResponse({ status: 503, statusText: 'Unavailable' }));

  beforeEach(() => {
    answers = [];
    resource = TestBed.runInInjectionContext(() => new LoadedResource<number>(() => answers.shift() ?? of(0), 0, TestBed.inject(DestroyRef)));
  });

  afterEach(() => TestBed.resetTestingModule());

  it('takes the answer of a quiet refresh without marking the resource as loading', () => {
    answers.push(of(7));

    resource.refresh();

    expect(resource.value()).toBe(7);
    expect(resource.loading()).toBe(false);
    expect(resource.answered()).toBe(true);
  });

  it('keeps the last value and shows no error when a quiet refresh fails, while a load shows it', () => {
    answers.push(of(7), failure(), failure());
    resource.load();

    resource.refresh();

    expect(resource.value()).toBe(7);
    expect(resource.errorKey()).toBeNull();

    resource.load();

    expect(resource.errorKey()).not.toBeNull();
    expect(resource.value()).toBe(7);
  });

  it('lets a running load finish instead of a quiet refresh, and shows the error of a refresh while no value arrived yet', () => {
    const pending = new Subject<number>();
    answers.push(pending.asObservable(), failure());
    resource.load();

    resource.refresh();
    pending.next(4);
    pending.complete();

    expect(resource.value()).toBe(4);
    expect(answers.length).toBe(1);

    const fresh = TestBed.runInInjectionContext(() => new LoadedResource<number>(() => failure(), 0, TestBed.inject(DestroyRef)));
    fresh.refresh();
    expect(fresh.errorKey()).not.toBeNull();
  });

  it('clears the error of a load once a quiet refresh worked', () => {
    answers.push(failure(), of(9));
    resource.load();
    expect(resource.errorKey()).not.toBeNull();

    resource.refresh();

    expect(resource.errorKey()).toBeNull();
    expect(resource.value()).toBe(9);
  });
});
