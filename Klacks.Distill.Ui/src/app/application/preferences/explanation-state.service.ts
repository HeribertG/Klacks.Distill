// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Remembers which collapsible explanations the owner has opened, so an explanation stays open after a reload and every other one
 * starts closed. Only the ids go to the browser storage (see expanded-explanations.helper).
 * @param id - The id of an explanation (lower-case words joined by hyphens)
 */
import { inject, Injectable, signal } from '@angular/core';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { expandedExplanationsOf, toExpandedExplanationsValue } from '../../domain/helpers/expanded-explanations.helper';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';

@Injectable({ providedIn: 'root' })
export class ExplanationStateService {
  private readonly storage = inject(PreferenceStorageService);
  private readonly expanded = signal<ReadonlySet<string>>(expandedExplanationsOf(this.storage.read(StorageKeys.EXPANDED_EXPLANATIONS)));

  isExpanded(id: string): boolean {
    return this.expanded().has(id);
  }

  toggle(id: string): void {
    const next = new Set(this.expanded());
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this.expanded.set(next);
    this.storage.write(StorageKeys.EXPANDED_EXPLANATIONS, toExpandedExplanationsValue(next));
  }
}
