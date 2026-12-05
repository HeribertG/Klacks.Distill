// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { PasskeyRequestOptionsJson } from '../../domain/models/session/passkey-request-options-json.interface';
import { BrowserPasskeyService } from './browser-passkey.service';
import { PasskeyCeremonyError } from './passkey-ceremony.error';
import { base64UrlToBytes, bytesToBase64Url, toCreationOptions, toRequestOptions } from './passkey-json.helper';

const OPTIONS: PasskeyRequestOptionsJson = {
  challenge: 'kY30Dr0B91eQrMQy7e4Anw',
  timeout: 300000,
  rpId: 'distill.klacks-software.ch',
  allowCredentials: [{ type: 'public-key', id: 'AQID', transports: ['internal'] }],
  userVerification: 'required',
};

class FakePublicKeyCredential {}

const bytes = (...values: number[]): ArrayBuffer => new Uint8Array(values).buffer;

describe('BrowserPasskeyService', () => {
  let service: BrowserPasskeyService;
  let get: ReturnType<typeof vi.fn>;
  let originalCredentials: PropertyDescriptor | undefined;

  beforeEach(() => {
    get = vi.fn();
    vi.stubGlobal('isSecureContext', true);
    vi.stubGlobal('PublicKeyCredential', FakePublicKeyCredential);
    originalCredentials = Object.getOwnPropertyDescriptor(globalThis.navigator, 'credentials');
    Object.defineProperty(globalThis.navigator, 'credentials', { value: { get, create: vi.fn() }, configurable: true });
    service = TestBed.inject(BrowserPasskeyService);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    if (originalCredentials) Object.defineProperty(globalThis.navigator, 'credentials', originalCredentials);
    else Reflect.deleteProperty(globalThis.navigator, 'credentials');
    TestBed.resetTestingModule();
  });

  const failureOf = async (promise: Promise<unknown>): Promise<string> => {
    try {
      await promise;
    } catch (error: unknown) {
      return error instanceof PasskeyCeremonyError ? error.reason : 'other';
    }
    return 'none';
  };

  it('works only in a secure context with the WebAuthn API', () => {
    expect(service.supported()).toBe(true);

    vi.stubGlobal('isSecureContext', false);
    expect(service.supported()).toBe(false);
  });

  it('turns the options into binary ones and the answer into base64url JSON', async () => {
    get.mockResolvedValue({
      id: 'AQID',
      rawId: bytes(1, 2, 3),
      type: 'public-key',
      response: { authenticatorData: bytes(4), clientDataJSON: bytes(5), signature: bytes(6), userHandle: bytes(7) },
    });

    const answer = await service.get(OPTIONS);

    const sent = get.mock.calls[0][0].publicKey as PublicKeyCredentialRequestOptions;
    expect(Array.from(new Uint8Array(sent.allowCredentials?.[0].id as ArrayBuffer))).toEqual([1, 2, 3]);
    expect(sent.rpId).toBe('distill.klacks-software.ch');
    expect(answer).toEqual({
      id: 'AQID',
      rawId: 'AQID',
      type: 'public-key',
      response: { authenticatorData: 'BA', clientDataJSON: 'BQ', signature: 'Bg', userHandle: 'Bw' },
      clientExtensionResults: {},
    });
  });

  it('sorts a browser failure into cancelled, known, unsupported or failed', async () => {
    get.mockRejectedValueOnce(new DOMException('no', 'NotAllowedError'));
    expect(await failureOf(service.get(OPTIONS))).toBe('cancelled');

    get.mockRejectedValueOnce(new DOMException('no', 'InvalidStateError'));
    expect(await failureOf(service.get(OPTIONS))).toBe('known');

    get.mockRejectedValueOnce(new Error('strange'));
    expect(await failureOf(service.get(OPTIONS))).toBe('failed');

    get.mockResolvedValueOnce(null);
    expect(await failureOf(service.get(OPTIONS))).toBe('cancelled');

    vi.stubGlobal('PublicKeyCredential', undefined);
    expect(await failureOf(service.get(OPTIONS))).toBe('unsupported');
  });

  it('converts base64url both ways without padding', () => {
    const value = base64UrlToBytes('-_8');
    expect(Array.from(value)).toEqual([251, 255]);
    expect(bytesToBase64Url(value.buffer)).toBe('-_8');
  });

  it('keeps the required resident key and user verification of the registration options', () => {
    const options = toCreationOptions({
      rp: { id: 'distill.klacks-software.ch', name: 'Klacks Distill' },
      user: { id: 'ZGlzdGlsbC1vd25lcg', name: 'owner', displayName: 'Klacks Distill' },
      challenge: 'AQID',
      pubKeyCredParams: [{ type: 'public-key', alg: -7 }],
      attestation: 'none',
      authenticatorSelection: { residentKey: 'required', userVerification: 'required' },
      excludeCredentials: [],
    });

    expect(options.authenticatorSelection).toEqual({ residentKey: 'required', userVerification: 'required' });
    expect(new TextDecoder().decode(options.user.id as ArrayBuffer)).toBe('distill-owner');
    expect(toRequestOptions(OPTIONS).userVerification).toBe('required');
  });
});
