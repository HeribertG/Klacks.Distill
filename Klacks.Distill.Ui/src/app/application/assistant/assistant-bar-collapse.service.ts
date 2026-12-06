// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether the assistant bar is folded to its round robot icon on this device: read once from the preference store (never from
 * the server), the same for every page because the bar lives in the shell. The default, and the state after expand, stores nothing;
 * only the folded state is stored, so a narrow device starts with the full bar until the owner folds it.
 * @param collapsed - The bar is folded to the round icon
 */
import { inject, Injectable, signal } from '@angular/core';
import { ASSISTANT_BAR_COLLAPSED_MARK } from '../../domain/constants/assistant-bar-position.constants';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';

@Injectable({ providedIn: 'root' })
export class AssistantBarCollapseService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly state = signal(this.storage.read(StorageKeys.ASSISTANT_BAR_COLLAPSED) === ASSISTANT_BAR_COLLAPSED_MARK);

  readonly collapsed = this.state.asReadonly();

  collapse(): void {
    this.state.set(true);
    this.storage.write(StorageKeys.ASSISTANT_BAR_COLLAPSED, ASSISTANT_BAR_COLLAPSED_MARK);
  }

  expand(): void {
    this.state.set(false);
    this.storage.remove(StorageKeys.ASSISTANT_BAR_COLLAPSED);
  }
}
