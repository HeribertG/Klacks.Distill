// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isApiUrl, pathWithoutQuery } from './api-url.helper';

describe('isApiUrl', () => {
  it.each(['/api/notes', '/api', '/api?x=1', '/api/session/login'])('accepts %s', (url) => {
    expect(isApiUrl(url)).toBe(true);
  });

  it.each(['/apix', '/assets/x.json', 'https://example.com/api/x', '', 'api/notes'])('refuses %s', (url) => {
    expect(isApiUrl(url)).toBe(false);
  });
});

describe('pathWithoutQuery', () => {
  it('drops the query and the fragment', () => {
    expect(pathWithoutQuery('/api/session?x=1')).toBe('/api/session');
    expect(pathWithoutQuery('/login#top')).toBe('/login');
    expect(pathWithoutQuery('/notes')).toBe('/notes');
  });
});
