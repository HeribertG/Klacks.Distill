// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to change the name and the icon of an account (any kind). The name field starts with the resolved name (empty for
 * a Slack workspace without a usable name), is trimmed and, when it changes, may not be empty or longer than 200 characters; the icon is one of the twelve account icons or the default of the
 * kind ("Standard"), chosen in a group of radio buttons that shows each icon in the colours of the theme. Saving sends only
 * what changed (nothing changed closes the dialog without a request); the page reads the list again afterwards, because the
 * server cleans the name. When it worked, a toast says so and the dialog closes; a refusal is said in the dialog; when the
 * account is gone or the session ended, the dialog closes by itself. While the request runs it cannot be closed or sent
 * again. Open it with openGuardedDialog and the injector of the page, so it shares the page service.
 * @param target - The account with its stored name, kind and icon, set by configure()
 * @param name - The name in the field
 * @param iconKey - The chosen icon; null for the default of the kind
 * @param busy - True while the change is saved
 * @param errorKey - i18n key of the reason it was not saved; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { AccountAppearanceChange } from '../../../../application/mailboxes/account-appearance-change.interface';
import { AccountAppearanceSave } from '../../../../application/mailboxes/account-appearance-save.interface';
import { MAILBOX_GONE_KEY } from '../../../../application/mailboxes/mailbox-text-keys.constants';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { MAIL_KIND } from '../../../../domain/constants/source-kinds.constants';
import { ACCOUNT_ICON_KEYS } from '../../../../domain/constants/account-icons.constants';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import { AccountIconKey } from '../../../../domain/models/mailboxes/account-icon-key.type';
import { AccountIconComponent } from '../../../icons/account-icon/account-icon.component';
import { ToastService } from '../../../toast/toast.service';
import { AccountAppearanceTarget } from './account-appearance-target.interface';

const DONE_KEY = 'account-appearance.done';
const NAME_REQUIRED_KEY = 'account-appearance.error.name-required';
const ICON_LABEL_PREFIX = 'account-icon.';

@Component({
  selector: 'app-account-appearance-dialog',
  imports: [TranslateModule, AccountIconComponent],
  templateUrl: './account-appearance-dialog.component.html',
  styleUrl: './account-appearance-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountAppearanceDialogComponent {
  private readonly page = inject(MailboxesPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  readonly activeModal = inject(NgbActiveModal);

  readonly target = signal<AccountAppearanceTarget | null>(null);
  readonly name = signal('');
  readonly iconKey = signal<AccountIconKey | null>(null);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);

  protected readonly iconKeys = ACCOUNT_ICON_KEYS;
  protected readonly nameMaxLength = MailboxLimits.NAME_MAX_LENGTH;
  protected readonly kind = computed(() => this.target()?.kind ?? MAIL_KIND);

  configure(target: AccountAppearanceTarget): void {
    this.target.set(target);
    this.name.set(target.name);
    this.iconKey.set(target.iconKey);
  }

  protected iconLabelKey(key: AccountIconKey): string {
    return ICON_LABEL_PREFIX + key;
  }

  cancel(): void {
    this.activeModal.dismiss();
  }

  submit(event: Event): void {
    event.preventDefault();
    const target = this.target();
    if (this.busy() || target === null) return;
    const name = this.name().trim();
    if (name !== target.name && name === '') {
      this.errorKey.set(NAME_REQUIRED_KEY);
      return;
    }
    const change = this.changeFor(target, name);
    if (Object.keys(change).length === 0) {
      this.activeModal.close(false);
      return;
    }
    this.errorKey.set(null);
    this.busy.set(true);
    this.page
      .changeAppearance(target.accountId, change)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe((save) => {
        this.busy.set(false);
        this.finish(save, name);
      });
  }

  private changeFor(target: AccountAppearanceTarget, name: string): AccountAppearanceChange {
    return {
      ...(name !== target.name ? { displayName: name } : {}),
      ...(this.iconKey() !== target.iconKey ? { iconKey: this.iconKey() } : {}),
    };
  }

  private finish(save: AccountAppearanceSave, name: string): void {
    if (save.stored) {
      this.toast.showSuccess(this.translate.instant(DONE_KEY, { name }));
      this.activeModal.close(true);
      return;
    }
    if (save.errorKey === null || save.errorKey === MAILBOX_GONE_KEY) {
      this.activeModal.dismiss();
      return;
    }
    this.errorKey.set(save.errorKey);
  }
}
