// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { USER_ACTIVATION } from './user-activation.token';

describe('USER_ACTIVATION', () => {
  const setActivation = (value: unknown): void => {
    Object.defineProperty(globalThis.navigator, 'userActivation', { value, configurable: true });
  };

  afterEach(() => {
    Reflect.deleteProperty(globalThis.navigator, 'userActivation');
    TestBed.resetTestingModule();
  });

  it('is true when the browser reports that the owner has acted on the page', () => {
    setActivation({ hasBeenActive: true, isActive: false });

    expect(TestBed.inject(USER_ACTIVATION)()).toBe(true);
  });

  it('is false when the owner has not acted yet', () => {
    setActivation({ hasBeenActive: false, isActive: false });

    expect(TestBed.inject(USER_ACTIVATION)()).toBe(false);
  });

  it('is false in a browser without user activation (Safari, older browsers)', () => {
    setActivation(undefined);

    expect(TestBed.inject(USER_ACTIVATION)()).toBe(false);
  });

  it('is read at the time of the call, not when the token is created', () => {
    setActivation({ hasBeenActive: false });
    const read = TestBed.inject(USER_ACTIVATION);

    setActivation({ hasBeenActive: true });

    expect(read()).toBe(true);
  });
});
