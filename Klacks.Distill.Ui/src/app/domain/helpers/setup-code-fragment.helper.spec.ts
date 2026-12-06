// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { hasSetupCodeFragment, setupCodeFromFragment } from './setup-code-fragment.helper';

describe('setupCodeFromFragment', () => {
  it('reads the code of the setup link with or without the leading hash, with or without separators and in any letter case', () => {
    expect(setupCodeFromFragment('#code=ABCD-EFGH-JKLM-NPQR')).toBe('ABCD-EFGH-JKLM-NPQR');
    expect(setupCodeFromFragment('code=abcd-efgh-jklm-npqr')).toBe('ABCD-EFGH-JKLM-NPQR');
    expect(setupCodeFromFragment('#code=ABCDEFGHJKLMNPQR')).toBe('ABCDEFGHJKLMNPQR');
  });

  it.each([
    [''],
    ['#'],
    ['#code='],
    ['#other=ABCD-EFGH-JKLM-NPQR'],
    ['#code=ABCD'],
    ['#code=ABCD-EFGH-JKLM-NPQ'],
    ['#code=ABCD-EFGH-JKLM-NPQRS'],
    ['#code=ABCD EFGH JKLM NPQR'],
    ['#code=ABCD-EFGH-JKLM-NPQ0'],
    ['#code=ABCD-EFGH-JKLM-NPQ1'],
    ['#code=<script>'],
    [`#code=ABCD-EFGH-JKLM-NPQR${'-'.repeat(60)}`],
  ])('ignores %s', (hash) => {
    expect(setupCodeFromFragment(hash)).toBeNull();
  });
});

describe('hasSetupCodeFragment', () => {
  it('names every fragment with a code key, valid or not, and no other', () => {
    expect(hasSetupCodeFragment('#code=ABCD-EFGH-JKLM-NPQR')).toBe(true);
    expect(hasSetupCodeFragment('#code=<b>')).toBe(true);
    expect(hasSetupCodeFragment('#accounts')).toBe(false);
    expect(hasSetupCodeFragment('')).toBe(false);
  });
});
