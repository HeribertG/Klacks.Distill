// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Carries one request "bring this note card into view" from another part of the page (a point of the briefing) to the notes page,
 * which focuses the card once its list is there and then clears the request. Only the newest request counts.
 * @param pending - The message reference id of the requested card; null when there is none
 */
import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class NoteFocusRequestService {
  private readonly requested = signal<string | null>(null);

  readonly pending = this.requested.asReadonly();

  request(messageRefId: string): void {
    this.requested.set(messageRefId);
  }

  clear(): void {
    this.requested.set(null);
  }
}
