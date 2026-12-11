// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile "Announced changes" of the profile page (security review 2026-12-06, narrowed by F47): while a change waits, the banner on top
 * of every page lists it with its cancel, so the tile does not show the same list a second time. The tile stays for a session signed in
 * with a recovery code while nothing waits: it says why protected changes would wait 48 hours and that only the owner's passkey or app
 * cancels them. It reads the shared state of the announced changes and shows a load error when that read failed.
 */
import { ChangeDetectionStrategy, Component, computed, inject, OnInit } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { PendingChangesStateService } from '../../../../application/session/pending-changes-state.service';

const LOAD_ERROR_KEY = 'profile.pending-changes.load-error';

@Component({
  selector: 'app-profile-pending-changes',
  imports: [TranslateModule],
  templateUrl: './profile-pending-changes.component.html',
  styleUrl: './profile-pending-changes.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.d-none]': '!visible() && !errorKey()' },
})
export class ProfilePendingChangesComponent implements OnInit {
  private readonly pending = inject(PendingChangesStateService);

  protected readonly errorKey = computed(() => (this.pending.loadFailed() ? LOAD_ERROR_KEY : null));
  protected readonly visible = computed(() => this.pending.restricted() && this.pending.changes().length === 0);

  ngOnInit(): void {
    this.pending.reload();
  }
}
