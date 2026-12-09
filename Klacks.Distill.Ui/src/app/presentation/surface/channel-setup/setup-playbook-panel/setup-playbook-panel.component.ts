// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows the setup playbook of the channel the guide stands at, inside the guide's bubble: what to have ready, the current step
 * with its reason, what comes after it, the provider playbooks the owner can pick, and for a failure its explanation in plain words
 * (the playbook's own text, else the general text the server names by its key, else the sentence that there is none yet) with the
 * next thing to do; the error itself stands only under "Details". The texts of the playbook come from the server in the owner's
 * language; the panel shows nothing without a run. It sits inside the bubble's status region,
 * so it declares no live region of its own.
 * @param run - The run of the playbook, null when the guide stands at no channel
 * @param pick - Switches the run to the provider playbook with this key
 * @param explainKey - The text key of a failure's general explanation; a key the guide does not know becomes the fallback key
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { SetupPlaybookRunService } from '../../../../application/setup-playbook/setup-playbook-run.service';
import { SETUP_PLAYBOOK_UNEXPLAINED_KEY } from '../../../../domain/constants/channel-setup.constants';
import { channelTextKey } from '../../../../domain/helpers/channel-text-key.helper';

@Component({
  selector: 'app-setup-playbook-panel',
  imports: [TranslateModule],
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
    return key === null ? SETUP_PLAYBOOK_UNEXPLAINED_KEY : channelTextKey(key);
  }
}
