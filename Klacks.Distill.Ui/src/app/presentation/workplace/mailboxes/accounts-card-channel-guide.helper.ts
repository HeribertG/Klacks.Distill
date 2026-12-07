// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Connects the accounts card with the channel setup guide; call it in the card's constructor (it needs the injection context). A kind
 * the guide asks for opens the card's add dialog of that kind at once (the same as "Konto hinzufügen" and that choice); every change of
 * the account list after the first answered read tells the guide, which then reloads its state and moves on.
 * @param guide - The channel setup guide
 * @param accounts - The card's account list
 * @param answered - True once a read of the list worked (before that the list is only its empty start value)
 * @param add - Opens the add dialog of one choice
 */
import { effect, untracked } from '@angular/core';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { AccountKindChoice } from './account-kind-dialog/account-kind-choice.type';
import { SOURCE_KIND_CHOICES } from './source-kind-choices.constants';

export function connectChannelGuide(
  guide: ChannelSetupGuideService,
  accounts: () => readonly unknown[],
  answered: () => boolean,
  add: (choice: AccountKindChoice) => void,
): void {
  effect(() => {
    if (guide.pendingAdd() === null) return;
    untracked(() => {
      const kind = guide.takePendingAdd();
      if (kind !== null) add(SOURCE_KIND_CHOICES[kind]);
    });
  });
  let seen: readonly unknown[] | null = null;
  effect(() => {
    const list = accounts();
    if (!answered()) return;
    untracked(() => {
      if (seen !== null && seen !== list) guide.accountsChanged();
      seen = list;
    });
  });
}
