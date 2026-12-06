// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile "Announced changes" of the profile page (security review 2026-12-06): shown only when a change waits or this session was signed
 * in with a recovery code. It lists every change a session signed in with a recovery code announced, with the time from when it may be
 * done (a passkey added there: from when it counts as the owner's), and offers "Cancel all" to a session that is not restricted (that also signs out every restricted session). A restricted
 * session sees why its changes wait and that only the owner's passkey or authenticator cancels them.
 * @param state - The last answer of the list; null until it is loaded or when loading failed
 * @param busy - The cancel is being sent
 * @param errorKey - i18n key of the failure of the last load or cancel; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { LanguageService } from '../../../../application/preferences/language.service';
import { PendingChangesService } from '../../../../application/session/pending-changes.service';
import { SIGN_IN_EVENT_KIND_FALLBACK_KEY, SIGN_IN_EVENT_KIND_KEYS } from '../../../../domain/constants/sign-in-event-keys.constants';
import { formatTimestamp } from '../../../../domain/helpers/date-format.helper';
import { PendingSecurityChange } from '../../../../domain/models/session/pending-security-change.interface';
import { PendingSecurityChanges } from '../../../../domain/models/session/pending-security-changes.interface';
import { RecoveryWayHandledError } from '../../../shared/recovery-way/recovery-way-handled.error';
import { ToastService } from '../../../toast/toast.service';

const LOAD_ERROR_KEY = 'profile.pending-changes.load-error';
const CANCEL_ERROR_KEY = 'profile.pending-changes.cancel-error';
const CANCELLED_KEY = 'profile.pending-changes.cancelled';
const EFFECTIVE_KEY = 'profile.pending-changes.effective';
const TRUSTED_FROM_KEY = 'profile.pending-changes.trusted-from';
const PASSKEY_ADDED_KIND = 'PasskeyAdded';

@Component({
  selector: 'app-profile-pending-changes',
  imports: [TranslateModule],
  templateUrl: './profile-pending-changes.component.html',
  styleUrl: './profile-pending-changes.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.d-none]': '!visible() && !errorKey()' },
})
export class ProfilePendingChangesComponent implements OnInit {
  private readonly service = inject(PendingChangesService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly language = inject(LanguageService).language;

  protected readonly state = signal<PendingSecurityChanges | null>(null);
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly visible = computed(() => {
    const state = this.state();
    return state !== null && (state.recoveryRestricted || state.changes.length > 0);
  });

  ngOnInit(): void {
    this.load();
  }

  protected kindKey(change: PendingSecurityChange): string {
    return SIGN_IN_EVENT_KIND_KEYS[change.kind] ?? SIGN_IN_EVENT_KIND_FALLBACK_KEY;
  }

  protected detailKey(change: PendingSecurityChange): string {
    return change.kind === PASSKEY_ADDED_KIND ? TRUSTED_FROM_KEY : EFFECTIVE_KEY;
  }

  protected time(value: string): string {
    return formatTimestamp(value, this.language());
  }

  protected cancelAll(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    this.service
      .cancel()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => {
          this.toast.showSuccess(this.translate.instant(CANCELLED_KEY));
          this.load();
        },
        error: (error: unknown) => {
          if (!(error instanceof RecoveryWayHandledError)) this.errorKey.set(CANCEL_ERROR_KEY);
        },
      });
  }

  private load(): void {
    this.service
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (state) => this.state.set(state),
        error: () => this.errorKey.set(LOAD_ERROR_KEY),
      });
  }
}
