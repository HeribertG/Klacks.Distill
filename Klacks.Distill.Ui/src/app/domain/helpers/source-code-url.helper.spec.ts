// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SOURCE_CODE_URL } from '../constants/source-code.constants';
import { toSourceCodeUrl } from './source-code-url.helper';

describe('toSourceCodeUrl', () => {
  it('links a development build to the repository itself', () => {
    expect(toSourceCodeUrl(SOURCE_CODE_URL, { version: '0.0.0', buildKey: 'dev' })).toBe(SOURCE_CODE_URL);
  });

  it('links a release build to the tag of exactly the running version', () => {
    expect(toSourceCodeUrl(SOURCE_CODE_URL, { version: '1.2.3', buildKey: 'abc123' })).toBe(`${SOURCE_CODE_URL}/tree/v1.2.3`);
  });
});
