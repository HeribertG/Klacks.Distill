// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';
import { SignInHaltReleaseService } from './sign-in-halt-release.service';

describe('SignInHaltReleaseService', () => {
  it('releases the halt of the given mailbox through the API', () => {
    const releaseSignInHalt = vi.fn(() => of(undefined));
    TestBed.configureTestingModule({ providers: [{ provide: DataSourceAccountsService, useValue: { releaseSignInHalt } }] });
    let released = false;

    TestBed.inject(SignInHaltReleaseService)
      .release('a1')
      .subscribe(() => (released = true));

    expect(releaseSignInHalt).toHaveBeenCalledWith('a1');
    expect(released).toBe(true);
  });
});
