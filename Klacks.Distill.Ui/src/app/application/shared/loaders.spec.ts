// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { LoadedResource } from './loaded-resource';
import { PagedListLoader } from './paged-list-loader';

const failure = (status: number): HttpErrorResponse => new HttpErrorResponse({ status, statusText: 'x' });
const page = (items: readonly string[]): PagedList<string> => ({ items, totalCount: items.length, page: 1, pageSize: 50 });

describe('the loaders of the page services', () => {
  let answers: Subject<unknown>[];
  const next = <T>(): Subject<T> => {
    const subject = new Subject<T>();
    answers.push(subject as Subject<unknown>);
    return subject;
  };
  const destroyRef = (): DestroyRef => TestBed.inject(DestroyRef);

  beforeEach(() => {
    answers = [];
  });

  describe('LoadedResource', () => {
    const create = () => new LoadedResource<readonly string[]>(() => next<readonly string[]>(), [], destroyRef());

    it('keeps the last good value and turns a failure into the generic text', () => {
      const resource = create();
      resource.load();
      answers[0].next(['a']);
      resource.load();
      answers[1].error(failure(500));

      expect(resource.value()).toEqual(['a']);
      expect(resource.errorKey()).toBe('errors.generic');
      expect(resource.loading()).toBe(false);
    });

    it('shows no text of its own on a 401: the session interceptor opens the sign-in page', () => {
      const resource = create();
      resource.load();
      answers[0].error(failure(401));

      expect(resource.errorKey()).toBeNull();
      expect(resource.loading()).toBe(false);
    });
  });

  describe('PagedListLoader', () => {
    const create = () => new PagedListLoader<number, string>(() => next<PagedList<string>>(), destroyRef());

    it('keeps only the answer of the newest query and turns a failure into the generic text', () => {
      const loader = create();
      loader.load(1);
      loader.load(2);
      answers[1].next(page(['two']));
      answers[0].next(page(['one']));
      expect(loader.result()?.items).toEqual(['two']);

      loader.load(3);
      answers[2].error(failure(500));
      expect(loader.errorKey()).toBe('errors.generic');
    });

    it('shows no text of its own on a 401: the session interceptor opens the sign-in page', () => {
      const loader = create();
      loader.load(1);
      answers[0].error(failure(401));

      expect(loader.errorKey()).toBeNull();
      expect(loader.loading()).toBe(false);
    });
  });
});
