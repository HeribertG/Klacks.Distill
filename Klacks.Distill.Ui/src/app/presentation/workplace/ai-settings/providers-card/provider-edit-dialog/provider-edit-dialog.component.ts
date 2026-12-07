// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to change one AI provider: name, address, API version, priority, whether it needs a key, the key and the enabled
 * switch (the id cannot be changed). The entries are checked before they are sent. The key is write-only: the field is empty when
 * the dialog opens (the server never returns a stored key), is emptied before every request and stays empty after a
 * success, a failure or a cancel, and an empty field keeps the stored key. A changed scheme, server or port makes the
 * server delete the stored key; the dialog warns before that happens, and also says so while "needs a key" is off for a provider
 * that holds a key (the server deletes the key when it is saved without the need). The address is checked with the one endpoint
 * rule of the API: https, or http to this computer, or http to another computer only without a key; a blank address checks the
 * stored one. The key is also emptied when the dialog is destroyed, which is what Esc and a click on the backdrop do. While
 * the save runs, the dialog cannot be closed or sent again (cancel is off and the opener refuses a dismiss), and it is no
 * longer busy when it closes itself. When the session ended (401) it closes without a text; when it is destroyed during the
 * save (also when the page ends), no toast follows. A successful save closes with the id of the provider when a key was saved
 * (ProviderDialogClose), so the card fetches and tests its models at once. Open it with openGuardedDialog and the injector of the page, so it shares
 * the page service.
 * @param provider - The provider that is edited, set by configure()
 * @param identity - The hidden user name next to the key field: the fixed text api-key: and the provider id, never the owner
 * @param providerName - The text of the name field
 * @param apiKey - The text of the key field; never kept after a save
 * @param clearKey - "Delete the stored key" is checked (the key field is hidden then)
 * @param baseUrl - The text of the address field
 * @param apiVersion - The text of the API version field
 * @param priorityText - The text of the priority field; parsed when it is sent
 * @param requiresApiKey - The provider needs an API key (the key field and "delete the stored key" are hidden and the typed
 * key is wiped when it does not)
 * @param isEnabled - The enabled switch as the owner set it
 * @param keyTyped - A key is typed that the save will store; saving it switches the provider on (the server does so too)
 * @param enabledShown - What the enabled switch shows: on while a key is typed, else as the owner set it
 * @param busy - True while the save runs
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { PROVIDER_ADDRESS_REQUIRED_KEY } from '../../../../../application/ai-settings/ai-settings-error-keys.constants';
import { AiSettingsPageService } from '../../../../../application/ai-settings/ai-settings-page.service';
import { ProviderSaveOutcome } from '../../../../../application/ai-settings/provider-save-outcome.interface';
import { COMMON_SAVED_KEY } from '../../../../../domain/constants/common-keys.constants';
import { AiSettingsLimits } from '../../../../../domain/constants/ai-settings-limits.constants';
import { endpointChanged } from '../../../../../domain/helpers/provider-address.helper';
import { parsePriority, providerAddressErrorKey, providerCommonErrorKey } from '../../../../../domain/helpers/provider-entry.helper';
import { apiKeyIdentity } from '../../../../../domain/helpers/secret-identity.helper';
import { LlmProvider } from '../../../../../domain/models/llm/llm-provider.interface';
import { ProviderForm } from '../../../../../domain/models/llm/provider-form.interface';
import { PasswordInputComponent } from '../../../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../../../shared/username-hint/username-hint.component';
import { ToastService } from '../../../../toast/toast.service';
import { ExplanationComponent } from '../../../../shared/explanation/explanation.component';
import { ProviderDialogClose } from '../provider-dialog-close.interface';

@Component({
  selector: 'app-provider-edit-dialog',
  imports: [TranslateModule, PasswordInputComponent, UsernameHintComponent, ExplanationComponent],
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
  readonly nameMaxLength = AiSettingsLimits.PROVIDER_NAME_MAX_LENGTH;
  readonly apiVersionMaxLength = AiSettingsLimits.API_VERSION_MAX_LENGTH;
  readonly priorityRange = { min: AiSettingsLimits.PRIORITY_MIN, max: AiSettingsLimits.PRIORITY_MAX };

  readonly provider = signal<LlmProvider | null>(null);
  readonly providerName = signal('');
  readonly apiKey = signal('');
  readonly clearKey = signal(false);
  readonly baseUrl = signal('');
  readonly apiVersion = signal('');
  readonly priorityText = signal(String(AiSettingsLimits.PRIORITY_DEFAULT));
  readonly requiresApiKey = signal(true);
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

  readonly showKeyDeleteHint = computed(() => this.provider()?.hasApiKey === true && !this.requiresApiKey());
  readonly keyTyped = computed(() => this.requiresApiKey() && !this.clearKey() && this.apiKey().trim() !== '');
  readonly enabledShown = computed(() => this.isEnabled() || this.keyTyped());

  constructor() {
    this.destroyRef.onDestroy(() => this.apiKey.set(''));
  }

  configure(provider: LlmProvider): void {
    this.provider.set(provider);
    this.providerName.set(provider.providerName);
    this.baseUrl.set(provider.baseUrl ?? '');
    this.apiVersion.set(provider.apiVersion ?? '');
    this.priorityText.set(String(provider.priority));
    this.requiresApiKey.set(provider.requiresApiKey);
    this.isEnabled.set(provider.isEnabled);
  }

  toggleClearKey(checked: boolean): void {
    this.clearKey.set(checked);
    if (checked) {
      this.apiKey.set('');
    }
  }

  toggleRequiresKey(checked: boolean): void {
    this.requiresApiKey.set(checked);
    if (!checked) {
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
    const form: ProviderForm = {
      providerName: this.providerName(),
      apiKey: this.requiresApiKey() ? this.apiKey() : '',
      clearApiKey: this.clearKey(),
      requiresApiKey: this.requiresApiKey(),
      baseUrl: this.baseUrl(),
      apiVersion: this.apiVersion(),
      priority: parsePriority(this.priorityText()) ?? AiSettingsLimits.PRIORITY_DEFAULT,
      isEnabled: this.isEnabled(),
    };
    const keySavedFor = form.apiKey.trim() !== '' && !form.clearApiKey ? provider.providerId : null;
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
        this.finish(outcome, keySavedFor);
      });
  }

  /** Runs after busy is false again, because closing the dialog asks the opener, which refuses while busy() is true. */
  private finish(outcome: ProviderSaveOutcome, keySavedFor: string | null): void {
    if (outcome.saved) {
      this.toast.showSuccess(this.translate.instant(COMMON_SAVED_KEY));
      const close: ProviderDialogClose = { keySavedFor };
      this.activeModal.close(close);
      return;
    }
    if (outcome.errorKey === null) {
      this.activeModal.dismiss();
      return;
    }
    this.errorKey.set(outcome.errorKey);
  }

  private clientCheckKey(provider: LlmProvider): string | null {
    const common = providerCommonErrorKey({
      providerName: this.providerName(),
      apiVersion: this.apiVersion(),
      priorityText: this.priorityText(),
    });
    if (common !== null) return common;
    const address = this.baseUrl().trim() || (provider.baseUrl ?? '');
    return address === '' ? PROVIDER_ADDRESS_REQUIRED_KEY : providerAddressErrorKey(address, this.requiresApiKey());
  }
}
