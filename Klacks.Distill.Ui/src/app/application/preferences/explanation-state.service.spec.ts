// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { ExplanationStateService } from './explanation-state.service';

describe('ExplanationStateService', () => {
  const setup = (stored: string | null) => {
    const storage = { read: vi.fn().mockReturnValue(stored), write: vi.fn() };
    TestBed.configureTestingModule({ providers: [{ provide: PreferenceStorageService, useValue: storage }] });
    return { storage, service: TestBed.inject(ExplanationStateService) };
  };

  afterEach(() => TestBed.resetTestingModule());

  it('starts every explanation closed when nothing is stored', () => {
    const { service } = setup(null);

    expect(service.isExpanded('ai-intro')).toBe(false);
  });

  it('keeps an explanation open that was stored as open', () => {
    const { service } = setup('ai-intro,budget-hint');

    expect(service.isExpanded('budget-hint')).toBe(true);
    expect(service.isExpanded('voice-hint')).toBe(false);
  });

  it('opens and closes an explanation and stores only the ids', () => {
    const { service, storage } = setup('budget-hint');

    service.toggle('ai-intro');
    expect(service.isExpanded('ai-intro')).toBe(true);
    expect(storage.write).toHaveBeenLastCalledWith(StorageKeys.EXPANDED_EXPLANATIONS, 'ai-intro,budget-hint');

    service.toggle('ai-intro');
    expect(service.isExpanded('ai-intro')).toBe(false);
    expect(storage.write).toHaveBeenLastCalledWith(StorageKeys.EXPANDED_EXPLANATIONS, 'budget-hint');
  });
});
