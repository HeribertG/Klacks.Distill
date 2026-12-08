// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The outcome of creating a pairing code: the code (for the caller only) or the i18n key of the refusal, or that the session ended.
 * The page service keeps none of it.
 * @param code - The created code; null when it was refused
 * @param errorKey - i18n key of the refusal; null when it worked or the session ended
 * @param sessionEnded - True when the API answered 401
 */
import { VaultPairingCode } from '../../domain/models/vault/vault-pairing-code.interface';

export interface VaultPairingCodeResult {
  readonly code: VaultPairingCode | null;
  readonly errorKey: string | null;
  readonly sessionEnded: boolean;
}
