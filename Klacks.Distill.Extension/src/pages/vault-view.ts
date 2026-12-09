// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the pages show as the state of the vault: the state of the service worker, with a paired vault that has no password yet
 * ("locked" and not initialised) shown as its own step, because its next action is to set the password, not to unlock.
 * @param status - The status the service worker answered
 */
import type { VaultStatus } from '../shared/vault-status.interface.js';
import type { VaultView } from './vault-view.type.js';

const NO_VAULT: VaultView = 'no-vault';

export function vaultView(status: VaultStatus): VaultView {
  return status.state === 'locked' && status.initialized === false ? NO_VAULT : status.state;
}
