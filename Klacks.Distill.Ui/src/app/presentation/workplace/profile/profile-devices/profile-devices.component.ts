// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile "Signed-in devices" of the profile page: every active sign-in of the owner (device type and browser, signed in, last used,
 * address at the sign-in; this browser marked), an icon per device that signs it out, and the button "Sign out everywhere" after a
 * question. Signing out this browser or everywhere opens the sign-in page. The tile provides the page service, so the data ends
 * with it.
 * @param busy - A sign-out is being asked or sent
 * @param errorKey - i18n key of the refusal of the last sign-out; null when there is none
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, Injector, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faRightFromBracket } from '@fortawesome/free-solid-svg-icons';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { LanguageService } from '../../../../application/preferences/language.service';
import { OwnerDevicesPageService } from '../../../../application/session/owner-devices-page.service';
import { WriteResult } from '../../../../application/shared/write-result.interface';
import { LOGIN_URL } from '../../../../domain/constants/app-paths.constants';
import {
  OWNER_DEVICE_BROWSER_FALLBACK_KEY,
  OWNER_DEVICE_BROWSER_KEYS,
  OWNER_DEVICE_PLATFORM_FALLBACK_KEY,
  OWNER_DEVICE_PLATFORM_KEYS,
} from '../../../../domain/constants/owner-device-keys.constants';
import { formatShortTimestamp } from '../../../../domain/helpers/date-format.helper';
import { OwnerDevice } from '../../../../domain/models/session/owner-device.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { ToastService } from '../../../toast/toast.service';
import { ExplainButtonComponent } from '../../../shared/explain-button/explain-button.component';

const EVERYWHERE_KEY = 'profile.devices.everywhere';
const EVERYWHERE_QUESTION_KEY = 'profile.devices.everywhere-question';
const SIGNED_OUT_KEY = 'profile.devices.signed-out';

@Component({
  selector: 'app-profile-devices',
  imports: [ExplainButtonComponent, TranslateModule, FaIconComponent, IconCommandDirective],
  providers: [OwnerDevicesPageService],
  templateUrl: './profile-devices.component.html',
  styleUrl: './profile-devices.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfileDevicesComponent implements OnInit {
  protected readonly page = inject(OwnerDevicesPageService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly language = inject(LanguageService).language;

  protected readonly signOutIcon = faRightFromBracket;
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);

  ngOnInit(): void {
    this.page.load();
  }

  protected time(value: string): string {
    return formatShortTimestamp(value, this.language(), Date.now());
  }

  protected platformKey(device: OwnerDevice): string {
    return OWNER_DEVICE_PLATFORM_KEYS[device.platform] ?? OWNER_DEVICE_PLATFORM_FALLBACK_KEY;
  }

  protected browserKey(device: OwnerDevice): string {
    return OWNER_DEVICE_BROWSER_KEYS[device.browser] ?? OWNER_DEVICE_BROWSER_FALLBACK_KEY;
  }

  protected signOut(device: OwnerDevice): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.send(this.page.signOutDevice(device));
  }

  protected signOutEverywhere(): void {
    if (this.busy()) return;
    this.busy.set(true);
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: EVERYWHERE_KEY,
          message: this.translate.instant(EVERYWHERE_QUESTION_KEY),
          confirmKey: EVERYWHERE_KEY,
        }),
    });
    dialog.result.then(
      () => this.send(this.page.signOutEverywhere()),
      () => this.busy.set(false),
    );
  }

  private send(request: Observable<WriteResult>): void {
    this.errorKey.set(null);
    request
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) {
          void this.router.navigateByUrl(LOGIN_URL);
          return;
        }
        if (result.errorKey !== null) {
          this.errorKey.set(result.errorKey);
          return;
        }
        this.toast.showSuccess(this.translate.instant(SIGNED_OUT_KEY));
      });
  }
}
