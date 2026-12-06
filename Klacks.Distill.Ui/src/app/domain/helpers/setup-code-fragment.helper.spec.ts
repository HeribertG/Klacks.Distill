// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SETUP_CODE_MAX_LENGTH } from '../constants/setup-code.constants';
import { setupCodeFromFragment } from './setup-code-fragment.helper';

describe('setupCodeFromFragment', () => {
  it('reads the code of the setup link with or without the leading hash and in any letter case', () => {
    expect(setupCodeFromFragment('#code=ABCD-EFGH-JKLM-NPQR')).toBe('ABCD-EFGH-JKLM-NPQR');
    expect(setupCodeFromFragment('code=abcd-efgh-jklm-npqr')).toBe('ABCD-EFGH-JKLM-NPQR');
  });

  it.each([
    [''],
    ['#'],
    ['#code='],
    ['#other=ABCD'],
    ['#code=ABCD EFGH'],
    ['#code=ABCD-EFGH-JKLM-NPQ0'],
    ['#code=ABCD-EFGH-JKLM-NPQ1'],
    ['#code=<script>'],
    [`#code=${'A'.repeat(SETUP_CODE_MAX_LENGTH + 1)}`],
  ])('ignores %s', (hash) => {
    expect(setupCodeFromFragment(hash)).toBeNull();
  });

  it('accepts a code of exactly the longest allowed length', () => {
    expect(setupCodeFromFragment(`#code=${'A'.repeat(SETUP_CODE_MAX_LENGTH)}`)).toBe('A'.repeat(SETUP_CODE_MAX_LENGTH));
  });
});
