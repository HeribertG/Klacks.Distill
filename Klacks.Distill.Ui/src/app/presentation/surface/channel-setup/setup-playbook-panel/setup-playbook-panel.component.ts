// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows the setup playbook of the channel the guide stands at, inside the guide's bubble: what to have ready, the current step
 * with its reason, what comes after it, the provider playbooks the owner can pick, and under "Details" the last error. The texts
 * come from the server in the owner's language; the panel shows nothing without a run. It sits inside the bubble's status region,
 * so it declares no live region of its own.
 * @param run - The run of the playbook, null when the guide stands at no channel
 * @param pick - Switches the run to the provider playbook with this key
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { SetupPlaybookRunService } from '../../../../application/setup-playbook/setup-playbook-run.service';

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
}
