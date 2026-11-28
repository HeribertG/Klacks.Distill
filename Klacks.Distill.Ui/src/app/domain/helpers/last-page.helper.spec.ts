// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { lastPageOf } from './last-page.helper';

describe('lastPageOf', () => {
  it.each<[number, number, number]>([
    [0, 50, 1],
    [1, 50, 1],
    [50, 50, 1],
    [51, 50, 2],
    [120, 50, 3],
  ])('gives for %s rows of %s per page the last page %s', (totalCount, pageSize, expected) => {
    expect(lastPageOf(totalCount, pageSize)).toBe(expected);
  });
});
