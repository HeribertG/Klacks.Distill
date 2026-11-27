// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { hasMissingScopesField } from './missing-scopes-body.helper';

describe('hasMissingScopesField', () => {
  it.each([
    [{ missingScopes: ['im:read'] }],
    [{ missingScopes: 'im:read' }],
    [{ type: 'about:blank', title: 'Precondition Failed', status: 412, missingScopes: [] }],
  ])('accepts an object with a missingScopes field (%j)', (body) => {
    expect(hasMissingScopesField(body)).toBe(true);
  });

  it.each([[null], [undefined], ['missingScopes'], [412], [['missingScopes']], [{ other: ['im:read'] }], [{ extensions: { missingScopes: ['im:read'] } }]])(
    'refuses anything else (%j)',
    (body) => {
      expect(hasMissingScopesField(body)).toBe(false);
    },
  );
});
