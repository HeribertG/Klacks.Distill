// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The line under a WhatsApp or Signal account that tells what the supervisor knows about its helper program: its last state in plain
 * words (or whether it runs at all), the number of notes since Distill started, the end of a temporary ban, that its restarts were
 * stopped (the account row then offers «Erneut versuchen») and why a restart was refused. The supervisor keeps this in memory only:
 * after Distill started it is empty until its first round (every 10 s), and then this line shows nothing.
 * @param session - The supervisor's entry of the account; null when it has none
 * @param restartErrorKey - i18n key of a refused restart; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { SESSION_STATE_KEYS } from '../../../../application/linked-devices/linked-device-text-keys.constants';
import { LanguageService } from '../../../../application/preferences/language.service';
import { LinkedDeviceSession } from '../../../../domain/models/linked-devices/linked-device-session.interface';
import { TimestampPipe } from '../../../shared/pipes/timestamp.pipe';

const RUNNING_KEY = 'linked-device.session.running';
const NOT_RUNNING_KEY = 'linked-device.session.not-running';

@Component({
  selector: 'app-linked-device-session',
  imports: [TranslateModule, TimestampPipe],
  templateUrl: './linked-device-session.component.html',
  styleUrl: './linked-device-session.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LinkedDeviceSessionComponent {
  readonly session = input<LinkedDeviceSession | null>(null);
  readonly restartErrorKey = input<string | null>(null);
  protected readonly language = inject(LanguageService).language;

  protected readonly stateKey = computed(() => {
    const session = this.session();
    if (session === null) return null;
    const state = session.state;
    if (state !== null && Object.hasOwn(SESSION_STATE_KEYS, state)) return SESSION_STATE_KEYS[state];
    return session.running ? RUNNING_KEY : NOT_RUNNING_KEY;
  });
}
