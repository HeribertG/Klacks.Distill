// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { AssistantBarCollapseService } from './assistant-bar-collapse.service';

describe('AssistantBarCollapseService', () => {
  const create = (): AssistantBarCollapseService => {
    TestBed.resetTestingModule();
    return TestBed.inject(AssistantBarCollapseService);
  };
  const stored = (): string | null => globalThis.localStorage.getItem(StorageKeys.ASSISTANT_BAR_COLLAPSED);

  beforeEach(() => globalThis.localStorage.clear());
  afterEach(() => {
    vi.restoreAllMocks();
    globalThis.localStorage.clear();
  });

  it('starts open when nothing is stored', () => {
    expect(create().collapsed()).toBe(false);
  });

  it('starts folded when the folded mark is stored', () => {
    globalThis.localStorage.setItem(StorageKeys.ASSISTANT_BAR_COLLAPSED, 'collapsed');

    expect(create().collapsed()).toBe(true);
  });

  it('starts open for any other stored text', () => {
    globalThis.localStorage.setItem(StorageKeys.ASSISTANT_BAR_COLLAPSED, 'true');

    expect(create().collapsed()).toBe(false);
  });

  it('stores the folded state and forgets it when unfolded', () => {
    const service = create();

    service.collapse();
    expect(service.collapsed()).toBe(true);
    expect(stored()).toBe('collapsed');

    service.expand();
    expect(service.collapsed()).toBe(false);
    expect(stored()).toBeNull();
  });

  it('still works when the browser storage throws', () => {
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    const service = create();

    expect(() => service.collapse()).not.toThrow();
    expect(service.collapsed()).toBe(true);
  });
});
