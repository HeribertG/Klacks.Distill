// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { routeErrorCodeOf } from './route-error-code.helper';

describe('routeErrorCodeOf', () => {
  it('reads the code of a JSON body and gives null for anything else', () => {
    expect(routeErrorCodeOf({ error: { code: 'ChangedMeanwhile' }, status: 409 })).toBe('ChangedMeanwhile');
    expect(routeErrorCodeOf({ error: { code: 3 } })).toBeNull();
    expect(routeErrorCodeOf({ error: 'text' })).toBeNull();
    expect(routeErrorCodeOf(new Error('network'))).toBeNull();
    expect(routeErrorCodeOf(null)).toBeNull();
  });
});
