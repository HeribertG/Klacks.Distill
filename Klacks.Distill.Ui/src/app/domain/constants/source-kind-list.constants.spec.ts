// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isSourceKind, SOURCE_KINDS } from './source-kind-list.constants';

describe('SOURCE_KINDS', () => {
  it('lists the nine kinds once each', () => {
    expect(SOURCE_KINDS).toHaveLength(9);
    expect(new Set(SOURCE_KINDS).size).toBe(9);
  });

  it('accepts a kind name and refuses anything else', () => {
    expect(isSourceKind('Imap')).toBe(true);
    expect(isSourceKind('Misskey')).toBe(true);
    expect(isSourceKind('Fax')).toBe(false);
    expect(isSourceKind('imap')).toBe(false);
    expect(isSourceKind(7)).toBe(false);
    expect(isSourceKind(null)).toBe(false);
    expect(isSourceKind(undefined)).toBe(false);
  });
});
