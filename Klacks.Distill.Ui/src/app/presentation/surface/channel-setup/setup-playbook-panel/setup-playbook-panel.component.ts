// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows the setup playbook of the channel the guide stands at, inside the guide's bubble: what to have ready, the current step
 * with its reason, what comes after it, the provider playbooks the owner can pick, and for a failure its explanation in plain words
 * (the playbook's own text, else the general text the server names by its key, else the sentence that there is none yet) with the
 * next thing to do; the error itself stands only under "Details". After the sign-in halt it offers the deliberate release of one
 * more try for the halted mailbox. When the playbook handed over to the assistant it says so, or, while the handover waits and no
 * AI is set up, that the assistant could help with an AI key. The texts of the playbook come from the server in the owner's
 * language; the panel shows nothing without a run. It sits inside the bubble's status region,
 * so it declares no live region of its own.
 * @param run - The run of the playbook, null when the guide stands at no channel
 * @param pick - Switches the run to the provider playbook with this key
 * @param explainKey - The text key of a failure's general explanation; no key and a key the guide does not know give the
 * sentence that there is no explanation yet
 * @param fallbackKey - The text key for a handover: the hint to set up the AI while it waits without one, else that the assistant
 * takes over
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { SetupPlaybookRunService } from '../../../../application/setup-playbook/setup-playbook-run.service';
import {
  CHANNEL_SETUP_TEXT_FALLBACK_KEY,
  SETUP_PLAYBOOK_FALLBACK_KEYS,
  SETUP_PLAYBOOK_UNEXPLAINED_KEY,
} from '../../../../domain/constants/channel-setup.constants';
import { channelTextKey } from '../../../../domain/helpers/channel-text-key.helper';
import { SetupPlaybookFallback } from '../../../../domain/models/setup-playbook/setup-playbook-fallback.interface';
import { SignInHaltReleaseComponent } from '../../../shared/sign-in-halt-release/sign-in-halt-release.component';

@Component({
  selector: 'app-setup-playbook-panel',
  imports: [TranslateModule, SignInHaltReleaseComponent],
  templateUrl: './setup-playbook-panel.component.html',
  styleUrl: './setup-playbook-panel.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SetupPlaybookPanelComponent {
  private readonly runs = inject(SetupPlaybookRunService);

  protected readonly run = this.runs.run;

  protected pick(key: string): void {
    this.runs.pick(key);
  }

  protected explainKey(key: string | null): string {
    const known = channelTextKey(key);
    return known === CHANNEL_SETUP_TEXT_FALLBACK_KEY ? SETUP_PLAYBOOK_UNEXPLAINED_KEY : known;
  }

  protected fallbackKey(fallback: SetupPlaybookFallback): string {
    return fallback.pending && !this.runs.aiReady() ? SETUP_PLAYBOOK_FALLBACK_KEYS.noAi : SETUP_PLAYBOOK_FALLBACK_KEYS.taken;
  }
}
