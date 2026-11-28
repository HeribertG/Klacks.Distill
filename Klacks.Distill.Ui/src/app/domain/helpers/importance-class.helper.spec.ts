// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importanceClassOf } from './importance-class.helper';

describe('importanceClassOf', () => {
  it.each([
    [5, 'importance-high'],
    [4, 'importance-high'],
    [3, 'importance-mid'],
    [2, 'importance-low'],
    [1, 'importance-low'],
  ])('gives importance %i the class %s', (importance, expected) => {
    expect(importanceClassOf(importance)).toBe(expected);
  });
});
