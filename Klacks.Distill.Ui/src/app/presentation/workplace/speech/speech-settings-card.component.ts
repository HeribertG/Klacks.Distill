// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Spracherkennung" of the section "Sprache" of the settings page: the engine (none, or the local service Klacks.Stt; no
 * cloud engine exists), the slider of the speech pause and the state of the service with an icon command to ask again. There is
 * no address, no key and no save button: Distill knows where Klacks.Stt runs (the start script hands it the address), and every
 * change is saved at once. The engine is saved as soon as it is chosen, one save at a time (the select is busy and disabled while it
 * runs); a refusal puts the select back and shows its text, a success shows a toast and reloads the settings and the state. The
 * slider of the speech pause (the silence that ends a recording of the assistant microphone) is a preference of this browser, not
 * of the server: it is stored when the slider is let go, never per step. When Klacks.Stt does not answer, the state says in words
 * that the speech recognition on this computer is not running and that the Distill start script starts it. The switch of the AI
 * correction (the default model mends obvious mishearings after the recognition; on by default) is saved at once like the engine,
 * sharing its busy state; a refusal puts the switch back. The switch of the local smoothing of German dictation (off by default) is
 * saved the same way; it is disabled with a note while no local cleanup service is configured (a switch left on stays
 * switchable off), says when the service does not answer
 * and shows a hint when recent smoothings were often too slow (the server never switches it off). The card provides the page service,
 * so the data ends with it.
 * @param busy - A save of the engine is running
 * @param errorKey - i18n key of the refusal of the last save; null when there is none
 * @param pauseMs - The speech pause shown by the slider, in milliseconds
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, linkedSignal, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { UpdateSpeechSettingsRequest } from '../../../domain/models/speech/update-speech-settings-request.interface';
import { SpeechInputPreferencesService } from '../../../application/speech/speech-input-preferences.service';
import { SpeechSettingsPageService } from '../../../application/speech/speech-settings-page.service';
import { SpeechPause } from '../../../domain/constants/assistant-speech.constants';
import { COMMON_SAVED_KEY } from '../../../domain/constants/common-keys.constants';
import { SpeechCleanupServiceState, SpeechEngine } from '../../../domain/constants/speech.constants';
import { clampPauseMs } from '../../../domain/helpers/speech-input-preferences.helper';
import { speechStatusTextKey } from '../../../domain/helpers/speech-status-text.helper';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ToastService } from '../../toast/toast.service';
import { SPEECH_SETTINGS_ICONS } from './speech-settings-icons.constants';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';

@Component({
  selector: 'app-speech-settings-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, ExplanationComponent],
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
  protected readonly pauseLimits = SpeechPause;
  protected readonly cleanupStates = SpeechCleanupServiceState;

  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly pauseMs = linkedSignal(() => this.preferences.pauseMs());
  protected readonly pauseParams = computed(() => ({ ms: this.pauseMs() }));

  protected readonly statusTextKey = computed(() => this.page.statusErrorKey() ?? speechStatusTextKey(this.page.status()));
  protected readonly statusReady = computed(() => this.page.statusErrorKey() === null && this.page.status()?.ready === true);

  ngOnInit(): void {
    this.page.load();
  }

  protected onEngine(select: HTMLSelectElement): void {
    const stored = this.page.settings();
    const engine = Object.values(SpeechEngine).find((candidate) => candidate === select.value);
    if (stored === null || engine === undefined || this.busy() || engine === stored.engine) {
      select.value = stored?.engine ?? SpeechEngine.LOCAL_STT;
      return;
    }
    this.save({ engine }, () => (select.value = stored.engine));
  }

  protected onAiCorrection(input: HTMLInputElement): void {
    const stored = this.page.settings();
    if (stored === null || this.busy()) {
      input.checked = stored?.aiCorrection ?? input.checked;
      return;
    }
    this.save({ engine: stored.engine, aiCorrection: input.checked }, () => (input.checked = stored.aiCorrection));
  }

  protected onCleanup(input: HTMLInputElement): void {
    const stored = this.page.settings();
    if (stored === null || this.busy() || (stored.cleanupService === SpeechCleanupServiceState.NOT_CONFIGURED && !stored.cleanup)) {
      input.checked = stored?.cleanup ?? input.checked;
      return;
    }
    this.save({ engine: stored.engine, cleanup: input.checked }, () => (input.checked = stored.cleanup));
  }

  protected previewPause(value: string): void {
    this.pauseMs.set(clampPauseMs(Number(value)));
  }

  protected savePause(value: string): void {
    this.preferences.setPauseMs(Number(value));
  }

  private save(request: UpdateSpeechSettingsRequest, revert: () => void): void {
    this.busy.set(true);
    this.errorKey.set(null);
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
          revert();
          return;
        }
        this.toast.showSuccess(this.translate.instant(COMMON_SAVED_KEY));
      });
  }
}
