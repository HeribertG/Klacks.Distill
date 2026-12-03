// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The helper list of the card "Konten": for WhatsApp and for Signal whether the optional helper program is installed and verified
 * (with its version, its build time and, when it is old, the advice to install the new version), or why it cannot be used (not
 * installed, refused by the check, still being checked, or the check failed). Without a usable helper the add choice of that network
 * is disabled; nothing here changes anything. One icon checks again (the API checks the binary on every call; this can take about
 * 10 s per network). The state lives in LinkedDevicesPageService, which the card provides.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { LinkedDevicesPageService } from '../../../../application/linked-devices/linked-devices-page.service';
import { LanguageService } from '../../../../application/preferences/language.service';
import { LINKED_DEVICE_NETWORKS } from '../../../../domain/constants/linked-devices.constants';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { TimestampPipe } from '../../../shared/pipes/timestamp.pipe';
import { LINKED_DEVICE_HELPERS_ICONS } from './linked-device-helpers-icons.constants';

@Component({
  selector: 'app-linked-device-helpers',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, TimestampPipe],
  templateUrl: './linked-device-helpers.component.html',
  styleUrl: './linked-device-helpers.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LinkedDeviceHelpersComponent {
  protected readonly linkedDevices = inject(LinkedDevicesPageService);
  protected readonly language = inject(LanguageService).language;
  protected readonly networks = LINKED_DEVICE_NETWORKS;
  protected readonly icons = LINKED_DEVICE_HELPERS_ICONS;
}
