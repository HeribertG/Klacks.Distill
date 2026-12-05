// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Converts between the JSON form of WebAuthn that the API speaks (binary fields base64url) and the binary objects of the browser
 * API, without the newer parse/toJSON helpers (not in every browser yet). Fields the browser does not need are left out.
 */
import { PasskeyCreationOptionsJson } from '../../domain/models/session/passkey-creation-options-json.interface';
import { PasskeyCredentialJson } from '../../domain/models/session/passkey-credential-json.interface';
import { PasskeyDescriptorJson } from '../../domain/models/session/passkey-descriptor-json.interface';
import { PasskeyRequestOptionsJson } from '../../domain/models/session/passkey-request-options-json.interface';

const PADDING_BLOCK = 4;
const PUBLIC_KEY: PublicKeyCredentialType = 'public-key';

export function base64UrlToBytes(value: string): Uint8Array<ArrayBuffer> {
  const base64 = value.replaceAll('-', '+').replaceAll('_', '/');
  const padded = base64.padEnd(Math.ceil(base64.length / PADDING_BLOCK) * PADDING_BLOCK, '=');
  const binary = atob(padded);
  const bytes = new Uint8Array(binary.length);
  for (let index = 0; index < binary.length; index++) bytes[index] = binary.charCodeAt(index);
  return bytes;
}

export function bytesToBase64Url(buffer: ArrayBuffer): string {
  let binary = '';
  for (const byte of new Uint8Array(buffer)) binary += String.fromCharCode(byte);
  return btoa(binary).replaceAll('+', '-').replaceAll('/', '_').replace(/=+$/, '');
}

const descriptor = (json: PasskeyDescriptorJson): PublicKeyCredentialDescriptor => ({
  type: PUBLIC_KEY,
  id: base64UrlToBytes(json.id),
  ...(json.transports ? { transports: [...json.transports] as AuthenticatorTransport[] } : {}),
});

export function toCreationOptions(json: PasskeyCreationOptionsJson): PublicKeyCredentialCreationOptions {
  return {
    rp: { ...json.rp },
    user: { id: base64UrlToBytes(json.user.id), name: json.user.name, displayName: json.user.displayName },
    challenge: base64UrlToBytes(json.challenge),
    pubKeyCredParams: json.pubKeyCredParams.map((parameter) => ({ type: PUBLIC_KEY, alg: parameter.alg })),
    timeout: json.timeout,
    attestation: json.attestation as AttestationConveyancePreference | undefined,
    authenticatorSelection: json.authenticatorSelection as AuthenticatorSelectionCriteria | undefined,
    excludeCredentials: (json.excludeCredentials ?? []).map(descriptor),
  };
}

export function toRequestOptions(json: PasskeyRequestOptionsJson): PublicKeyCredentialRequestOptions {
  return {
    challenge: base64UrlToBytes(json.challenge),
    timeout: json.timeout,
    rpId: json.rpId,
    allowCredentials: (json.allowCredentials ?? []).map(descriptor),
    userVerification: json.userVerification as UserVerificationRequirement | undefined,
  };
}

export function registrationToJson(credential: PublicKeyCredential): PasskeyCredentialJson {
  const response = credential.response as AuthenticatorAttestationResponse;
  const transports = typeof response.getTransports === 'function' ? response.getTransports() : [];
  return {
    id: credential.id,
    rawId: bytesToBase64Url(credential.rawId),
    type: credential.type,
    response: {
      attestationObject: bytesToBase64Url(response.attestationObject),
      clientDataJSON: bytesToBase64Url(response.clientDataJSON),
      transports,
    },
    clientExtensionResults: {},
  };
}

export function assertionToJson(credential: PublicKeyCredential): PasskeyCredentialJson {
  const response = credential.response as AuthenticatorAssertionResponse;
  return {
    id: credential.id,
    rawId: bytesToBase64Url(credential.rawId),
    type: credential.type,
    response: {
      authenticatorData: bytesToBase64Url(response.authenticatorData),
      clientDataJSON: bytesToBase64Url(response.clientDataJSON),
      signature: bytesToBase64Url(response.signature),
      userHandle: response.userHandle ? bytesToBase64Url(response.userHandle) : null,
    },
    clientExtensionResults: {},
  };
}
