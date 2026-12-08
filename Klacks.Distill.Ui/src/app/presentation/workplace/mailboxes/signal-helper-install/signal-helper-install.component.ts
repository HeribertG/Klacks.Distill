// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The command «Hilfsprogramm einspielen» (or «Neue Version einspielen») for the Signal helper, as an icon with a tooltip, followed by
 * the progress and the result in plain words; used by the add dialog and by a Signal account of the card "Konten". The install itself
 * and its result live in the root service, so one install runs at a time everywhere and whoever shows helper state reads again after
 * a success (see SignalHelperInstallService.installs); the last result is forgotten when the command
 * appears, so an old message never shows up again.
 * @param idPrefix - Prefix of the element ids (button "-install", progress "-installing", result "-install-result")
 * @param offered - True while Distill can install the helper (shows the command); false keeps only the progress and the last result,
 *   so the success message stays after the command disappeared
 * @param update - True when a newer version is published: the label says «Neue Version einspielen»
 */
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faDownload } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule } from '@ngx-translate/core';
import { SignalHelperInstallService } from '../../../../application/linked-devices/signal-helper-install.service';
import {
  SIGNAL_HELPER_INSTALL_KEY,
  SIGNAL_HELPER_INSTALLING_KEY,
  SIGNAL_HELPER_UPDATE_KEY,
} from '../../../../application/linked-devices/signal-helper-install-text-keys.constants';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';

@Component({
  selector: 'app-signal-helper-install',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './signal-helper-install.component.html',
  styleUrl: './signal-helper-install.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SignalHelperInstallComponent {
  readonly idPrefix = input.required<string>();
  readonly offered = input(true);
  readonly update = input(false);

  protected readonly install = inject(SignalHelperInstallService);
  protected readonly icon = faDownload;
  protected readonly installKey = SIGNAL_HELPER_INSTALL_KEY;
  protected readonly updateKey = SIGNAL_HELPER_UPDATE_KEY;
  protected readonly installingKey = SIGNAL_HELPER_INSTALLING_KEY;

  constructor() {
    this.install.reset();
  }

  protected start(): void {
    this.install.install();
  }
}
