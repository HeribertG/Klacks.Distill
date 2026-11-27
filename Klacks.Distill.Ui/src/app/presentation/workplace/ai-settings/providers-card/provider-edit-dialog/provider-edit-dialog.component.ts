// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to change one AI provider: key, address and the enabled switch. The key is write-only: the field is empty when
 * the dialog opens (the server never returns a stored key), is emptied before every request and stays empty after a
 * success, a failure or a cancel, and an empty field keeps the stored key. A changed scheme, server or port makes the
 * server delete the stored key; the dialog warns before that happens. The key is also emptied when the dialog is destroyed,
 * which is what Esc and a click on the backdrop do. While the save runs, the dialog cannot be closed or sent again (cancel is
 * off and the opener refuses a dismiss), and it is no longer busy when it closes itself. When the session ended (401) it
 * closes without a text; when it is destroyed during the save (also when the page ends), no toast follows. Open it with
 * openGuardedDialog and the injector of the page, so it shares the page service.
 * @param provider - The provider that is edited, set by configure()
 * @param identity - The hidden user name next to the key field: the fixed text api-key: and the provider id, never the owner
 * @param apiKey - The text of the key field; never kept after a save
 * @param clearKey - "Delete the stored key" is checked (the key field is hidden then)
 * @param baseUrl - The text of the address field
 * @param isEnabled - The enabled switch
 * @param busy - True while the save runs
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import {
  PROVIDER_ADDRESS_INVALID_KEY,
  PROVIDER_ADDRESS_REQUIRED_KEY,
} from '../../../../../application/ai-settings/ai-settings-error-keys.constants';
import { AiSettingsPageService } from '../../../../../application/ai-settings/ai-settings-page.service';
import { ProviderSaveOutcome } from '../../../../../application/ai-settings/provider-save-outcome.interface';
import { AiSettingsLimits } from '../../../../../domain/constants/ai-settings-limits.constants';
import { endpointChanged, isAbsoluteHttpUrl } from '../../../../../domain/helpers/provider-address.helper';
import { apiKeyIdentity } from '../../../../../domain/helpers/secret-identity.helper';
import { LlmProvider } from '../../../../../domain/models/llm/llm-provider.interface';
import { PasswordInputComponent } from '../../../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../../../shared/username-hint/username-hint.component';
import { ToastService } from '../../../../toast/toast.service';

const SAVED_KEY = 'common.saved';

@Component({
  selector: 'app-provider-edit-dialog',
  imports: [TranslateModule, PasswordInputComponent, UsernameHintComponent],
  templateUrl: './provider-edit-dialog.component.html',
  styleUrl: './provider-edit-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProviderEditDialogComponent {
  private readonly page = inject(AiSettingsPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  readonly activeModal = inject(NgbActiveModal);

  readonly keyMaxLength = AiSettingsLimits.API_KEY_MAX_LENGTH;
  readonly addressMaxLength = AiSettingsLimits.BASE_URL_MAX_LENGTH;

  readonly provider = signal<LlmProvider | null>(null);
  readonly apiKey = signal('');
  readonly clearKey = signal(false);
  readonly baseUrl = signal('');
  readonly isEnabled = signal(true);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly keyEmptied = signal(false);

  readonly identity = computed(() => apiKeyIdentity(this.provider()?.providerId ?? ''));
  readonly showAddressWarning = computed(() => {
    const provider = this.provider();
    return (
      provider !== null &&
      provider.hasApiKey &&
      !this.clearKey() &&
      this.apiKey().trim() === '' &&
      endpointChanged(provider.baseUrl, this.baseUrl())
    );
  });

  constructor() {
    this.destroyRef.onDestroy(() => this.apiKey.set(''));
  }

  configure(provider: LlmProvider): void {
    this.provider.set(provider);
    this.baseUrl.set(provider.baseUrl ?? '');
    this.isEnabled.set(provider.isEnabled);
  }

  toggleClearKey(checked: boolean): void {
    this.clearKey.set(checked);
    if (checked) {
      this.apiKey.set('');
    }
  }

  cancel(): void {
    this.apiKey.set('');
    this.activeModal.dismiss();
  }

  submit(event: Event): void {
    event.preventDefault();
    const provider = this.provider();
    if (this.busy() || provider === null) return;
    const clientKey = this.clientCheckKey(provider);
    if (clientKey !== null) {
      this.errorKey.set(clientKey);
      this.keyEmptied.set(false);
      return;
    }
    const form = { apiKey: this.apiKey(), clearApiKey: this.clearKey(), baseUrl: this.baseUrl(), isEnabled: this.isEnabled() };
    this.keyEmptied.set(form.apiKey.trim() !== '');
    this.apiKey.set('');
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .saveProvider(provider, form)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe((outcome) => {
        this.busy.set(false);
        this.finish(outcome);
      });
  }

  /** Runs after busy is false again, because closing the dialog asks the opener, which refuses while busy() is true. */
  private finish(outcome: ProviderSaveOutcome): void {
    if (outcome.saved) {
      this.toast.showSuccess(this.translate.instant(SAVED_KEY));
      this.activeModal.close(true);
      return;
    }
    if (outcome.errorKey === null) {
      this.activeModal.dismiss();
      return;
    }
    this.errorKey.set(outcome.errorKey);
  }

  private clientCheckKey(provider: LlmProvider): string | null {
    const address = this.baseUrl().trim();
    if (address === '') {
      return provider.baseUrl === null ? PROVIDER_ADDRESS_REQUIRED_KEY : null;
    }
    return isAbsoluteHttpUrl(address) ? null : PROVIDER_ADDRESS_INVALID_KEY;
  }
}
