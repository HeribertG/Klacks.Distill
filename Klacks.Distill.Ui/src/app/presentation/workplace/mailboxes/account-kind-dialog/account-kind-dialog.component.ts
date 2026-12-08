// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Small dialog that asks what is to be added: a mailbox (the mailbox dialog follows), a Slack account (the Slack dialog
 * follows), a Telegram account (the Telegram dialog follows), a WhatsApp or Signal account (the linking dialog follows; offered only
 * when the helper program of that network, which comes with Distill, is present and verified; otherwise the choice is disabled and
 * says why, also while the helper list is still being checked, and offers to check again; a usable but old helper adds the age
 * warning; for Signal, when the server can install its helper itself, the icon «Hilfsprogramm einspielen» (or «Neue Version
 * einspielen» when a newer one is published) installs it and reads the helper list again, with progress and result), a Mastodon account (the Mastodon dialog follows) a Hacker News account (the Hacker News dialog follows) a Discourse forum (the Discourse dialog follows) or a Misskey server (the Misskey dialog follows), each with one plain sentence. It closes with the choice and is dismissed on cancel, Esc or a click on the
 * backdrop. Open it with openGuardedDialog and the page's injector.
 */
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { LinkedDevicesPageService } from '../../../../application/linked-devices/linked-devices-page.service';
import { SIGNAL_HELPER_UPDATE_AVAILABLE_KEY } from '../../../../application/linked-devices/signal-helper-install-text-keys.constants';
import { SIGNAL_NETWORK, WHATSAPP_NETWORK } from '../../../../domain/constants/linked-devices.constants';
import { LinkedDeviceHelperInfo } from '../../../../domain/models/linked-devices/linked-device-helper-info.interface';
import { LinkedDeviceNetwork } from '../../../../domain/models/linked-devices/linked-device-network.type';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { SignalHelperInstallComponent } from '../signal-helper-install/signal-helper-install.component';
import { ACCOUNT_KIND_DIALOG_ICONS } from './account-kind-dialog-icons.constants';
import { AccountKindChoice } from './account-kind-choice.type';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const MAIL_CHOICE: AccountKindChoice = 'mail';
const SLACK_CHOICE: AccountKindChoice = 'slack';
const TELEGRAM_CHOICE: AccountKindChoice = 'telegram';
const WHATSAPP_CHOICE: AccountKindChoice = 'whatsapp';
const SIGNAL_CHOICE: AccountKindChoice = 'signal';
const MASTODON_CHOICE: AccountKindChoice = 'mastodon';
const HACKER_NEWS_CHOICE: AccountKindChoice = 'hacker-news';
const DISCOURSE_CHOICE: AccountKindChoice = 'discourse';
const MISSKEY_CHOICE: AccountKindChoice = 'misskey';

@Component({
  selector: 'app-account-kind-dialog',
  imports: [TranslateModule, ExplanationComponent, FaIconComponent, IconCommandDirective, SignalHelperInstallComponent],
  templateUrl: './account-kind-dialog.component.html',
  styleUrl: './account-kind-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountKindDialogComponent {
  readonly activeModal = inject(NgbActiveModal);
  protected readonly linkedDevices = inject(LinkedDevicesPageService);
  protected readonly icons = ACCOUNT_KIND_DIALOG_ICONS;
  protected readonly updateAvailableKey = SIGNAL_HELPER_UPDATE_AVAILABLE_KEY;
  readonly whatsAppNetwork = WHATSAPP_NETWORK;
  readonly signalNetwork = SIGNAL_NETWORK;
  readonly whatsAppUnavailableKey = computed(() => this.linkedDevices.unavailableKey(WHATSAPP_NETWORK));
  readonly signalUnavailableKey = computed(() => this.linkedDevices.unavailableKey(SIGNAL_NETWORK));
  readonly whatsAppAging = computed(() => this.agingHelperOf(WHATSAPP_NETWORK));
  readonly signalAging = computed(() => this.agingHelperOf(SIGNAL_NETWORK));
  readonly signalUpdate = computed(() => this.linkedDevices.helperOf(SIGNAL_NETWORK)?.updateAvailable === true);
  readonly signalInstallable = computed(() => this.linkedDevices.signalInstallOffered());

  constructor() {
    if (!this.linkedDevices.helpersAnswered()) this.linkedDevices.loadHelpers();
  }

  checkHelpersAgain(): void {
    this.linkedDevices.loadHelpers();
  }

  chooseMail(): void {
    this.activeModal.close(MAIL_CHOICE);
  }

  chooseSlack(): void {
    this.activeModal.close(SLACK_CHOICE);
  }

  chooseTelegram(): void {
    this.activeModal.close(TELEGRAM_CHOICE);
  }

  chooseWhatsApp(): void {
    if (this.whatsAppUnavailableKey() === null) this.activeModal.close(WHATSAPP_CHOICE);
  }

  chooseSignal(): void {
    if (this.signalUnavailableKey() === null) this.activeModal.close(SIGNAL_CHOICE);
  }

  chooseMastodon(): void {
    this.activeModal.close(MASTODON_CHOICE);
  }

  chooseHackerNews(): void {
    this.activeModal.close(HACKER_NEWS_CHOICE);
  }

  chooseDiscourse(): void {
    this.activeModal.close(DISCOURSE_CHOICE);
  }

  chooseMisskey(): void {
    this.activeModal.close(MISSKEY_CHOICE);
  }

  private agingHelperOf(network: LinkedDeviceNetwork): LinkedDeviceHelperInfo | null {
    const helper = this.linkedDevices.helperOf(network);
    return helper?.available === true && helper.ageWarning ? helper : null;
  }
}
