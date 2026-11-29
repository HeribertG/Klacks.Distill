// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { httpsLinkOf } from './https-link.helper';

describe('httpsLinkOf', () => {
  it('gives an https address as the browser reads it', () => {
    expect(httpsLinkOf('https://platform.example.org/docs')).toBe('https://platform.example.org/docs');
    expect(httpsLinkOf(' https://platform.example.org ')).toBe('https://platform.example.org/');
  });

  it.each(['http://platform.example.org/docs', 'javascript:alert(1)', 'data:text/html,x', 'ftp://example.org', '//example.org', 'docs', '', '  '])(
    'gives nothing for "%s"',
    (value) => {
      expect(httpsLinkOf(value)).toBeNull();
    },
  );

  it('gives nothing for a missing address', () => {
    expect(httpsLinkOf(null)).toBeNull();
  });
});
