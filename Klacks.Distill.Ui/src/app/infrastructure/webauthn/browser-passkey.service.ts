// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The WebAuthn API of the browser behind one door, so the page logic can be tested without an authenticator: whether passkeys work
 * here, and the creation and use of a passkey from the API's JSON options. A failure is sorted by its DOMException name into a
 * PasskeyCeremonyError: NotAllowedError and AbortError (cancelled or timed out) are cancelled, InvalidStateError (this device already
 * holds one) is known, a missing API is unsupported, everything else failed.
 */
import { Injectable } from '@angular/core';
import { PasskeyCreationOptionsJson } from '../../domain/models/session/passkey-creation-options-json.interface';
import { PasskeyCredentialJson } from '../../domain/models/session/passkey-credential-json.interface';
import { PasskeyFailure } from '../../domain/models/session/passkey-failure.type';
import { PasskeyRequestOptionsJson } from '../../domain/models/session/passkey-request-options-json.interface';
import { PasskeyCeremonyError } from './passkey-ceremony.error';
import { assertionToJson, registrationToJson, toCreationOptions, toRequestOptions } from './passkey-json.helper';

const FAILURE_BY_NAME: Readonly<Record<string, PasskeyFailure>> = {
  NotAllowedError: 'cancelled',
  AbortError: 'cancelled',
  InvalidStateError: 'known',
  NotSupportedError: 'unsupported',
  SecurityError: 'unsupported',
};

const failureOf = (error: unknown): PasskeyCeremonyError =>
  error instanceof PasskeyCeremonyError
    ? error
    : new PasskeyCeremonyError((error instanceof DOMException ? FAILURE_BY_NAME[error.name] : undefined) ?? 'failed');

@Injectable({ providedIn: 'root' })
export class BrowserPasskeyService {
  supported(): boolean {
    return globalThis.isSecureContext === true && typeof globalThis.PublicKeyCredential === 'function' && !!globalThis.navigator?.credentials;
  }

  async create(options: PasskeyCreationOptionsJson): Promise<PasskeyCredentialJson> {
    return registrationToJson(await this.call(() => globalThis.navigator.credentials.create({ publicKey: toCreationOptions(options) })));
  }

  async get(options: PasskeyRequestOptionsJson): Promise<PasskeyCredentialJson> {
    return assertionToJson(await this.call(() => globalThis.navigator.credentials.get({ publicKey: toRequestOptions(options) })));
  }

  private async call(ceremony: () => Promise<Credential | null>): Promise<PublicKeyCredential> {
    if (!this.supported()) throw new PasskeyCeremonyError('unsupported');
    let credential: Credential | null;
    try {
      credential = await ceremony();
    } catch (error: unknown) {
      throw failureOf(error);
    }
    if (credential === null) throw new PasskeyCeremonyError('cancelled');
    return credential as PublicKeyCredential;
  }
}
