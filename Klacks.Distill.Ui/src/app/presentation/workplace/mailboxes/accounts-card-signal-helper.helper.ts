// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the helper list for the accounts card whenever the set of its Signal accounts changes (and never without one), so a Signal
 * account can offer «Hilfsprogramm einspielen»; call it in the card's constructor (it needs the injection context).
 * @param accounts - The card's account list
 * @param linkedDevices - The card's WhatsApp and Signal data flow
 */
import { computed, effect, untracked } from '@angular/core';
import { LinkedDevicesPageService } from '../../../application/linked-devices/linked-devices-page.service';
import { SIGNAL_KIND } from '../../../domain/constants/source-kinds.constants';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';

const ID_SEPARATOR = ',';

export function watchSignalAccounts(accounts: () => readonly SourceAccountSummary[], linkedDevices: LinkedDevicesPageService): void {
  const signalIds = computed(() =>
    accounts()
      .filter((account) => account.kind === SIGNAL_KIND)
      .map((account) => account.id)
      .join(ID_SEPARATOR),
  );
  effect(() => {
    if (signalIds() !== '') untracked(() => linkedDevices.loadHelpers());
  });
}
