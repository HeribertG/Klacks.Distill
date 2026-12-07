// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether the owner signs in without the authenticator app, with a passkey only (the internet-mode setup chose a passkey): then
 * the password alone is never a way in, so the step-up asks for the passkey and the profile says the passkey signs him in.
 * @param status - The second-factor status the API answered
 * @param passkeysEnabled - True in the internet mode, where passkeys exist
 */
import { SecondFactorStatus } from '../models/session/second-factor-status.interface';

export function isPasskeyOnlyOwner(status: SecondFactorStatus, passkeysEnabled: boolean): boolean {
  return passkeysEnabled && !status.totpEnabled && (status.passkeyCount ?? 0) > 0;
}
