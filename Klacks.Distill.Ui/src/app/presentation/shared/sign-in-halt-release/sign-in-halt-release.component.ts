// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The deliberate release after the sign-in halt: shown below the outcome of a connection test. It renders nothing unless that
 * outcome is the halt (three rejected passwords) and the mailbox is known; then it offers one button that allows exactly one more
 * try, and says below it that the try is released or that the release failed. Another outcome clears both, so a second halt offers
 * the release again. It declares no live region of its own: its hosts place it inside one.
 * @param outcomeKey - The text key of the outcome shown above; only the key of the halt shows anything
 * @param accountId - The id of the halted mailbox; null hides the release
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { SignInHaltReleaseService } from '../../../application/mailboxes/sign-in-halt-release.service';
import { SIGN_IN_HALT_KEYS } from '../../../domain/constants/sign-in-halt.constants';

@Component({
  selector: 'app-sign-in-halt-release',
  imports: [TranslateModule],
  templateUrl: './sign-in-halt-release.component.html',
  styleUrl: './sign-in-halt-release.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignInHaltReleaseComponent {
  private readonly halts = inject(SignInHaltReleaseService);

  readonly outcomeKey = input<string | null>(null);
  readonly accountId = input<string | null>(null);

  protected readonly keys = SIGN_IN_HALT_KEYS;
  protected readonly busy = signal(false);
  protected readonly messageKey = signal<string | null>(null);
  private readonly released = signal(false);
  protected readonly offered = computed(() => this.outcomeKey() === SIGN_IN_HALT_KEYS.halted && this.accountId() !== null && !this.released());

  constructor() {
    effect(() => {
      if (this.outcomeKey() === SIGN_IN_HALT_KEYS.halted) return;
      this.released.set(false);
      this.messageKey.set(null);
    });
  }

  protected release(): void {
    const id = this.accountId();
    if (id === null || this.busy()) return;
    this.busy.set(true);
    this.halts.release(id).subscribe({
      next: () => {
        this.busy.set(false);
        this.released.set(true);
        this.messageKey.set(SIGN_IN_HALT_KEYS.released);
      },
      error: () => {
        this.busy.set(false);
        this.messageKey.set(SIGN_IN_HALT_KEYS.error);
      },
    });
  }
}
