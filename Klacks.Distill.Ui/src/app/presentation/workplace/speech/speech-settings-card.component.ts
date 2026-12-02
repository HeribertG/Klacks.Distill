// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Spracherkennung" of the section "Sprache" of the settings page: the engine (none, or the local service Klacks.Stt; no
 * cloud engine exists), the address of Klacks.Stt and its key, the state of the service with an icon command to ask again, and
 * the save icon in the header, which is switched off while nothing differs from the stored settings. The address is shown for
 * the local engine only and is checked like the API does (https, or http only to this computer); an address on another host,
 * port or protocol makes the server delete the stored key, which the card warns about before the save. The key is write-only:
 * the key field is shown only for an address on another computer, or while a key is stored or typed (Klacks.Stt on this
 * computer runs without one); the field is empty when the card opens, is emptied before every request and when the card ends, a stored key is only
 * announced, and a checkbox deletes it. A refusal is shown in words by its status and by the field the API names; a successful
 * save shows a toast and reloads the settings and the state; the save icon waits for that reload, so it is never switched on
 * for a moment with the old settings. One save runs at a time. The card provides the page service, so the data ends with it.
 * The slider of the speech pause (the silence that ends a recording of the assistant microphone) is a preference of this
 * browser, not of the server: it is outside the form and the save icon and is stored as soon as the slider is let go.
 * @param engine - The engine as chosen in the form
 * @param address - The text of the address field (kept as typed)
 * @param apiKey - The text of the key field; never kept after a save
 * @param clearKey - "Delete the stored key" is checked (the key field is hidden then)
 * @param busy - A save is running
 * @param errorKey - i18n key of the refusal of the last save or of the entries; null when there is none
 * @param addressInvalid - The last refusal is about the address (empty, too long or not allowed)
 * @param keyEmptied - The key field was emptied by a failed save that carried a typed key
 * @param pauseMs - The speech pause shown by the slider, in milliseconds
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, linkedSignal, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { SpeechInputPreferencesService } from '../../../application/speech/speech-input-preferences.service';
import { SpeechSettingsPageService } from '../../../application/speech/speech-settings-page.service';
import { SpeechPause } from '../../../domain/constants/assistant-speech.constants';
import { COMMON_SAVED_KEY } from '../../../domain/constants/common-keys.constants';
import { AiSettingsLimits } from '../../../domain/constants/ai-settings-limits.constants';
import { SPEECH_ADDRESS_ERROR_KEYS } from '../../../domain/constants/speech-error-keys.constants';
import { SPEECH_LOCAL_URL_EXAMPLE, SpeechEngine } from '../../../domain/constants/speech.constants';
import { endpointChanged, isOtherComputerAddress } from '../../../domain/helpers/provider-address.helper';
import { speechKeyIdentity } from '../../../domain/helpers/secret-identity.helper';
import { clampPauseMs } from '../../../domain/helpers/speech-input-preferences.helper';
import { speechFormErrorKey, speechSettingsChanged, speechSettingsRequest } from '../../../domain/helpers/speech-settings-form.helper';
import { speechStatusTextKey } from '../../../domain/helpers/speech-status-text.helper';
import { SpeechEngineName } from '../../../domain/models/speech/speech-engine.type';
import { SpeechSettingsForm } from '../../../domain/models/speech/speech-settings-form.interface';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { PasswordInputComponent } from '../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../shared/username-hint/username-hint.component';
import { ToastService } from '../../toast/toast.service';
import { SPEECH_SETTINGS_ICONS } from './speech-settings-icons.constants';

@Component({
  selector: 'app-speech-settings-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, PasswordInputComponent, UsernameHintComponent],
  providers: [SpeechSettingsPageService],
  templateUrl: './speech-settings-card.component.html',
  styleUrl: './speech-settings-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpeechSettingsCardComponent implements OnInit {
  protected readonly page = inject(SpeechSettingsPageService);
  private readonly preferences = inject(SpeechInputPreferencesService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly icons = SPEECH_SETTINGS_ICONS;
  protected readonly engines = SpeechEngine;
  protected readonly example = { example: SPEECH_LOCAL_URL_EXAMPLE };
  protected readonly exampleAddress = SPEECH_LOCAL_URL_EXAMPLE;
  protected readonly secretIdentity = speechKeyIdentity();
  protected readonly addressMaxLength = AiSettingsLimits.BASE_URL_MAX_LENGTH;
  protected readonly keyMaxLength = AiSettingsLimits.API_KEY_MAX_LENGTH;
  protected readonly pauseLimits = SpeechPause;

  protected readonly engine = linkedSignal<SpeechEngineName>(() => this.page.settings()?.engine ?? SpeechEngine.NONE);
  protected readonly address = linkedSignal(() => this.page.settings()?.localSttUrl ?? '');
  protected readonly apiKey = signal('');
  protected readonly clearKey = signal(false);
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly keyEmptied = signal(false);
  protected readonly pauseMs = linkedSignal(() => this.preferences.pauseMs());
  protected readonly pauseParams = computed(() => ({ ms: this.pauseMs() }));

  protected readonly addressInvalid = computed(() => {
    const key = this.errorKey();
    return key !== null && SPEECH_ADDRESS_ERROR_KEYS.includes(key);
  });
  protected readonly local = computed(() => this.engine() === SpeechEngine.LOCAL_STT);
  protected readonly form = computed<SpeechSettingsForm>(() => ({
    engine: this.engine(),
    address: this.address(),
    apiKey: this.apiKey(),
    clearKey: this.clearKey(),
  }));
  protected readonly changed = computed(() => {
    const stored = this.page.settings();
    return stored !== null && speechSettingsChanged(this.form(), stored);
  });
  protected readonly keyShown = computed(
    () => this.page.settings()?.hasApiKey === true || this.apiKey().trim() !== '' || isOtherComputerAddress(this.address()),
  );
  protected readonly keyWillBeDropped = computed(() => {
    const stored = this.page.settings();
    return (
      stored !== null &&
      stored.hasApiKey &&
      this.local() &&
      !this.clearKey() &&
      this.apiKey().trim() === '' &&
      endpointChanged(stored.localSttUrl, this.address())
    );
  });
  protected readonly statusTextKey = computed(() => this.page.statusErrorKey() ?? speechStatusTextKey(this.page.status()));
  protected readonly statusReady = computed(() => this.page.statusErrorKey() === null && this.page.status()?.ready === true);

  constructor() {
    this.destroyRef.onDestroy(() => this.apiKey.set(''));
  }

  ngOnInit(): void {
    this.page.load();
  }

  protected onEngine(value: string): void {
    const engine = Object.values(SpeechEngine).find((candidate) => candidate === value);
    if (engine === undefined) return;
    this.engine.set(engine);
    this.errorKey.set(null);
  }

  protected onAddress(value: string): void {
    this.address.set(value);
    this.errorKey.set(null);
  }

  protected previewPause(value: string): void {
    this.pauseMs.set(clampPauseMs(Number(value)));
  }

  protected savePause(value: string): void {
    this.preferences.setPauseMs(Number(value));
  }

  protected onClearKey(checked: boolean): void {
    this.clearKey.set(checked);
    if (checked) this.apiKey.set('');
  }

  protected save(event: Event): void {
    event.preventDefault();
    const stored = this.page.settings();
    if (this.busy() || this.page.settingsLoading() || stored === null || !this.changed()) return;
    const form = this.form();
    const invalid = speechFormErrorKey(form);
    this.errorKey.set(invalid);
    this.keyEmptied.set(false);
    if (invalid !== null) return;
    const request = speechSettingsRequest(form, stored);
    const keyTyped = form.apiKey.trim() !== '';
    this.apiKey.set('');
    this.busy.set(true);
    this.page
      .save(request)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        this.errorKey.set(result.errorKey);
        if (result.errorKey !== null) {
          this.keyEmptied.set(keyTyped);
          return;
        }
        this.clearKey.set(false);
        this.toast.showSuccess(this.translate.instant(COMMON_SAVED_KEY));
      });
  }
}
