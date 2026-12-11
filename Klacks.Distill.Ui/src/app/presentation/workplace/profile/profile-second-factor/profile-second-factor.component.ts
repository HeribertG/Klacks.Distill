// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile "Authenticator app" of the profile page: whether an authenticator is connected and since when, how many recovery codes are left,
 * and the dialogs to connect or replace it, to make new recovery codes and (local mode only) to remove it. An owner of the internet mode
 * without the app (the setup chose a passkey) sees that he signs in with the passkey, his recovery codes left, the renewal of the codes
 * and the offer to connect the app as well. Every change needs a sign-in
 * within the last 15 minutes; the step-up dialog asks for it on the way. After a dialog that changed something the state is read again.
 * @param status - The state as the API reported it; null before the first answer
 * @param errorKey - i18n key of a failed read; null when there is none
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, Injector, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { LanguageService } from '../../../../application/preferences/language.service';
import { SecondFactorService } from '../../../../application/session/second-factor.service';
import { SessionService } from '../../../../application/session/session.service';
import { isPasskeyOnlyOwner } from '../../../../domain/helpers/passkey-only-owner.helper';
import { SECOND_FACTOR_LOAD_ERROR_KEY } from '../../../../application/session/session-error-keys.constants';
import { formatTimestamp } from '../../../../domain/helpers/date-format.helper';
import { SecondFactorStatus } from '../../../../domain/models/session/second-factor-status.interface';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { DisableTotpDialogComponent } from '../disable-totp-dialog/disable-totp-dialog.component';
import { canLeaveRecoveryCodes, RecoveryCodesDialogComponent } from '../recovery-codes-dialog/recovery-codes-dialog.component';
import { canLeaveTotpEnrolment, TotpEnrolmentDialogComponent } from '../totp-enrolment-dialog/totp-enrolment-dialog.component';
import { ExplainButtonComponent } from '../../../shared/explain-button/explain-button.component';

const ENROLMENT_TITLE_ID = 'totp-enrolment-title';
const RECOVERY_CODES_TITLE_ID = 'recovery-codes-title';
const DISABLE_TITLE_ID = 'disable-totp-title';

@Component({
  selector: 'app-profile-second-factor',
  imports: [ExplainButtonComponent, TranslateModule],
  templateUrl: './profile-second-factor.component.html',
  styleUrl: './profile-second-factor.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileSecondFactorComponent implements OnInit {
  private readonly secondFactor = inject(SecondFactorService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly language = inject(LanguageService).language;
  private readonly passkeysEnabled = inject(SessionService).passkeysEnabled;

  protected readonly status = signal<SecondFactorStatus | null>(null);
  protected readonly errorKey = signal<string | null>(null);

  protected withPasskeyOnly(status: SecondFactorStatus): boolean {
    return isPasskeyOnlyOwner(status, this.passkeysEnabled());
  }

  ngOnInit(): void {
    this.load();
  }

  protected since(status: SecondFactorStatus): string {
    return formatTimestamp(status.totpEnrolledUtc, this.language());
  }

  protected openEnrolment(): void {
    this.reloadAfter(
      openGuardedDialog(this.modal, TotpEnrolmentDialogComponent, {
        injector: this.injector,
        titleId: ENROLMENT_TITLE_ID,
        staticBackdrop: true,
        canLeave: canLeaveTotpEnrolment,
        configure: (dialog) => dialog.currentCodeNeeded.set(this.currentCodeNeeded()),
      }).result,
    );
  }

  protected openRecoveryCodes(): void {
    this.reloadAfter(
      openGuardedDialog(this.modal, RecoveryCodesDialogComponent, {
        injector: this.injector,
        titleId: RECOVERY_CODES_TITLE_ID,
        staticBackdrop: true,
        canLeave: canLeaveRecoveryCodes,
        configure: (dialog) => dialog.currentCodeNeeded.set(this.currentCodeNeeded()),
      }).result,
    );
  }

  protected openDisable(): void {
    this.reloadAfter(openGuardedDialog(this.modal, DisableTotpDialogComponent, { injector: this.injector, titleId: DISABLE_TITLE_ID }).result);
  }

  private currentCodeNeeded(): boolean {
    const status = this.status();
    return status !== null && status.totpEnabled && status.replaceNeedsCurrentCode;
  }

  private reloadAfter(result: Promise<unknown>): void {
    result.then(
      () => this.load(),
      () => undefined,
    );
  }

  private load(): void {
    this.secondFactor
      .status()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (status) => {
          this.errorKey.set(null);
          this.status.set(status);
        },
        error: () => this.errorKey.set(SECOND_FACTOR_LOAD_ERROR_KEY),
      });
  }
}