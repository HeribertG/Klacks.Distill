// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells the cards of the section "Sprache" that the stored speech settings changed (the recognition card saved), so the card of
 * the voice reads its state again. It carries no data, only a counter that grows with each change.
 * @param revision - How many times the settings were changed since the page was opened
 */
import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class SpeechSettingsRevisionService {
  private readonly counter = signal(0);

  readonly revision = this.counter.asReadonly();

  changed(): void {
    this.counter.update((count) => count + 1);
  }
}
