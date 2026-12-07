// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to add an AI provider: id (cannot be changed later), name, address, API version, priority, whether it needs a key,
 * the key and the enabled switch, which is off for a new provider without a key; a key typed shows it on and saving the key
 * switches the provider on (the server does so too) and closes with its id, so the card fetches and tests its models. The
 * entries are checked before they are sent, with the rules of the API; a refusal of the API is explained inside the dialog.
 * The key is write-only: it only passes into the request, the field is emptied before every request and stays empty after a
 * success, a failure or a cancel, and it is also emptied when the dialog is destroyed (Esc, a click on the backdrop). While
 * the save runs, the dialog cannot be closed or sent again, and it is no longer busy when it closes itself. When the session
 * ended (401) it closes without a text; when it is destroyed during the save, no toast follows. Open it with
 * openGuardedDialog and the injector of the page, so it shares the page service.
 * @param providerId - The text of the id field
 * @param providerName - The text of the name field
 * @param baseUrl - The text of the address field
 * @param apiVersion - The text of the API version field
 * @param priorityText - The text of the priority field; parsed when it is sent
 * @param requiresApiKey - The provider needs an API key (the key field is hidden when it does not)
 * @param apiKey - The text of the key field; never kept after a save
 * @param isEnabled - The enabled switch as the owner set it, off at first
 * @param keyTyped - A key is typed that the save will store
 * @param enabledShown - What the enabled switch shows: on while a key is typed, else as the owner set it
 * @param busy - True while the save runs
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { AiSettingsPageService } from '../../../../../application/ai-settings/ai-settings-page.service';
import { ProviderSaveOutcome } from '../../../../../application/ai-settings/provider-save-outcome.interface';
import { COMMON_SAVED_KEY } from '../../../../../domain/constants/common-keys.constants';
import { AiSettingsLimits } from '../../../../../domain/constants/ai-settings-limits.constants';
import { parsePriority, providerAddErrorKey } from '../../../../../domain/helpers/provider-entry.helper';
import { apiKeyIdentity } from '../../../../../domain/helpers/secret-identity.helper';
import { PasswordInputComponent } from '../../../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../../../shared/username-hint/username-hint.component';
import { ToastService } from '../../../../toast/toast.service';
import { ExplanationComponent } from '../../../../shared/explanation/explanation.component';
import { ProviderDialogClose } from '../provider-dialog-close.interface';

@Component({
  selector: 'app-provider-add-dialog',
  imports: [TranslateModule, PasswordInputComponent, UsernameHintComponent, ExplanationComponent],
  templateUrl: './provider-add-dialog.component.html',
  styleUrl: './provider-add-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProviderAddDialogComponent {
  private readonly page = inject(AiSettingsPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  readonly activeModal = inject(NgbActiveModal);

  readonly idMaxLength = AiSettingsLimits.PROVIDER_ID_MAX_LENGTH;
  readonly nameMaxLength = AiSettingsLimits.PROVIDER_NAME_MAX_LENGTH;
  readonly addressMaxLength = AiSettingsLimits.BASE_URL_MAX_LENGTH;
  readonly apiVersionMaxLength = AiSettingsLimits.API_VERSION_MAX_LENGTH;
  readonly keyMaxLength = AiSettingsLimits.API_KEY_MAX_LENGTH;
  readonly priorityRange = { min: AiSettingsLimits.PRIORITY_MIN, max: AiSettingsLimits.PRIORITY_MAX };

  readonly providerId = signal('');
  readonly providerName = signal('');
  readonly baseUrl = signal('');
  readonly apiVersion = signal('');
  readonly priorityText = signal(String(AiSettingsLimits.PRIORITY_DEFAULT));
  readonly requiresApiKey = signal(true);
  readonly apiKey = signal('');
  readonly isEnabled = signal(false);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly keyEmptied = signal(false);

  readonly identity = computed(() => apiKeyIdentity(this.providerId().trim()));
  readonly keyTyped = computed(() => this.requiresApiKey() && this.apiKey().trim() !== '');
  readonly enabledShown = computed(() => this.isEnabled() || this.keyTyped());

  constructor() {
    this.destroyRef.onDestroy(() => this.apiKey.set(''));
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
    if (this.busy()) return;
    const clientKey = this.clientCheckKey();
    if (clientKey !== null) {
      this.errorKey.set(clientKey);
      this.keyEmptied.set(false);
      return;
    }
    const form = {
      providerId: this.providerId(),
      providerName: this.providerName(),
      apiKey: this.requiresApiKey() ? this.apiKey() : '',
      requiresApiKey: this.requiresApiKey(),
      baseUrl: this.baseUrl(),
      apiVersion: this.apiVersion(),
      isEnabled: this.isEnabled(),
      priority: parsePriority(this.priorityText()) ?? AiSettingsLimits.PRIORITY_DEFAULT,
    };
    const keySavedFor = form.apiKey.trim() !== '' ? form.providerId.trim() : null;
    this.keyEmptied.set(form.apiKey.trim() !== '');
    this.apiKey.set('');
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .addProvider(form)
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

  private clientCheckKey(): string | null {
    return providerAddErrorKey({
      providerId: this.providerId(),
      providerName: this.providerName(),
      baseUrl: this.baseUrl(),
      requiresApiKey: this.requiresApiKey(),
      apiVersion: this.apiVersion(),
      priorityText: this.priorityText(),
    });
  }
}
