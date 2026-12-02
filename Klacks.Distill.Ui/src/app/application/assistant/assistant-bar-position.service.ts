// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The place of the floating assistant bar on this device: the offset in pixels from its default place, read once from the
 * preference store (never from the server). moveTo changes the offset while the owner drags or presses a key and stores
 * nothing; commit stores it (the home place stores nothing at all); reset returns to the default place and forgets the stored offset.
 * The offset is what the owner chose, not what fits: a smaller window clamps the bar on screen but keeps the chosen offset.
 * @param offset - The offset from the default place as the owner chose it
 */
import { inject, Injectable, signal } from '@angular/core';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { BAR_HOME, isBarHome, offsetOf, offsetValue } from '../../domain/helpers/assistant-bar-position.helper';
import { AssistantBarOffset } from '../../domain/models/assistant/assistant-bar-offset.interface';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';

@Injectable({ providedIn: 'root' })
export class AssistantBarPositionService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly current = signal<AssistantBarOffset>(offsetOf(this.storage.read(StorageKeys.ASSISTANT_BAR_OFFSET)));

  readonly offset = this.current.asReadonly();

  moveTo(offset: AssistantBarOffset): void {
    this.current.set(offset);
  }

  commit(): void {
    const offset = this.current();
    if (isBarHome(offset)) {
      this.storage.remove(StorageKeys.ASSISTANT_BAR_OFFSET);
    } else {
      this.storage.write(StorageKeys.ASSISTANT_BAR_OFFSET, offsetValue(offset));
    }
  }

  reset(): void {
    this.current.set(BAR_HOME);
    this.storage.remove(StorageKeys.ASSISTANT_BAR_OFFSET);
  }
}
