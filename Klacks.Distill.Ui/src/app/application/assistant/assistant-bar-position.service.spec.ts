// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { AssistantBarPositionService } from './assistant-bar-position.service';

describe('AssistantBarPositionService', () => {
  const create = (): AssistantBarPositionService => {
    TestBed.resetTestingModule();
    return TestBed.inject(AssistantBarPositionService);
  };
  const stored = (): string | null => TestBed.inject(PreferenceStorageService).read(StorageKeys.ASSISTANT_BAR_OFFSET);

  beforeEach(() => globalThis.localStorage.clear());
  afterEach(() => {
    vi.restoreAllMocks();
    globalThis.localStorage.clear();
  });

  it('starts at the default place when nothing is stored', () => {
    expect(create().offset()).toEqual({ x: 0, y: 0 });
  });

  it('reads the stored offset once when it is created', () => {
    globalThis.localStorage.setItem(StorageKeys.ASSISTANT_BAR_OFFSET, '-40,-120');

    expect(create().offset()).toEqual({ x: -40, y: -120 });
  });

  it('falls back to the default place for a damaged stored value', () => {
    globalThis.localStorage.setItem(StorageKeys.ASSISTANT_BAR_OFFSET, 'left,top');

    expect(create().offset()).toEqual({ x: 0, y: 0 });
  });

  it('moves without storing, and stores on commit', () => {
    const service = create();

    service.moveTo({ x: 10, y: -20 });
    expect(service.offset()).toEqual({ x: 10, y: -20 });
    expect(stored()).toBeNull();

    service.commit();
    expect(stored()).toBe('10,-20');
    expect(create().offset()).toEqual({ x: 10, y: -20 });
  });

  it('stores nothing for the default place', () => {
    const service = create();
    service.moveTo({ x: 5, y: 5 });
    service.commit();
    service.moveTo({ x: 0, y: 0 });
    service.commit();

    expect(stored()).toBeNull();
  });

  it('returns to the default place and forgets the stored offset on reset', () => {
    const service = create();
    service.moveTo({ x: 5, y: 5 });
    service.commit();

    service.reset();

    expect(service.offset()).toEqual({ x: 0, y: 0 });
    expect(stored()).toBeNull();
  });

  it('works without browser storage', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    const service = create();

    service.moveTo({ x: 1, y: 2 });
    expect(() => service.commit()).not.toThrow();
    expect(service.offset()).toEqual({ x: 1, y: 2 });
  });
});
