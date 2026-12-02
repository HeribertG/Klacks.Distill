// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechSaveErrorKeys } from '../constants/speech-error-keys.constants';
import { SpeechSettingsForm } from '../models/speech/speech-settings-form.interface';
import { SpeechSettings } from '../models/speech/speech-settings.interface';
import { normalizeSpeechAddress, sameSpeechAddress } from './speech-address.helper';
import { speechFormErrorKey, speechSettingsChanged, speechSettingsRequest } from './speech-settings-form.helper';

const STORED_URL = 'http://127.0.0.1:8099/';

const stored = (overrides: Partial<SpeechSettings> = {}): SpeechSettings => ({ engine: 'LocalStt', localSttUrl: STORED_URL, hasApiKey: false, spokenReplies: true, replyVoice: 'supertonic:F1', ...overrides });
const form = (overrides: Partial<SpeechSettingsForm> = {}): SpeechSettingsForm => ({
  engine: 'LocalStt',
  address: STORED_URL,
  apiKey: '',
  clearKey: false,
  ...overrides,
});

describe('speech address', () => {
  it('trims and adds one trailing slash, and leaves an empty text empty', () => {
    expect(normalizeSpeechAddress(' http://127.0.0.1:8099 ')).toBe(STORED_URL);
    expect(normalizeSpeechAddress(STORED_URL)).toBe(STORED_URL);
    expect(normalizeSpeechAddress('   ')).toBe('');
  });

  it('compares a typed address with the stored one after that, and a blank field with no stored address', () => {
    expect(sameSpeechAddress('http://127.0.0.1:8099', STORED_URL)).toBe(true);
    expect(sameSpeechAddress('http://127.0.0.1:8100', STORED_URL)).toBe(false);
    expect(sameSpeechAddress('', null)).toBe(true);
    expect(sameSpeechAddress('http://localhost:1/', null)).toBe(false);
  });
});

describe('speechSettingsChanged', () => {
  it('is false for the stored values, also with the address typed without the trailing slash', () => {
    expect(speechSettingsChanged(form(), stored())).toBe(false);
    expect(speechSettingsChanged(form({ address: 'http://127.0.0.1:8099' }), stored())).toBe(false);
  });

  it('is true for another engine, another address, a typed key or "delete the key"', () => {
    expect(speechSettingsChanged(form({ engine: 'None' }), stored())).toBe(true);
    expect(speechSettingsChanged(form({ address: 'http://127.0.0.1:1/' }), stored())).toBe(true);
    expect(speechSettingsChanged(form({ apiKey: 'k' }), stored())).toBe(true);
    expect(speechSettingsChanged(form({ clearKey: true }), stored())).toBe(true);
  });

  it('counts only the shown fields: with the engine "None" a typed address or key changes nothing', () => {
    const none = stored({ engine: 'None', localSttUrl: null });

    expect(speechSettingsChanged(form({ engine: 'None', address: 'x', apiKey: 'k', clearKey: true }), none)).toBe(false);
    expect(speechSettingsChanged(form({ address: '' }), stored({ localSttUrl: null }))).toBe(false);
    expect(speechSettingsChanged(form({ engine: 'LocalStt', address: STORED_URL }), none)).toBe(true);
  });

  it('ignores a key of only blanks', () => {
    expect(speechSettingsChanged(form({ apiKey: '   ' }), stored())).toBe(false);
  });
});

describe('speechFormErrorKey', () => {
  it('has nothing to say for the engine "None", whatever the other fields hold', () => {
    expect(speechFormErrorKey(form({ engine: 'None', address: '' }))).toBeNull();
  });

  it('asks for an address for the local engine', () => {
    expect(speechFormErrorKey(form({ address: '  ' }))).toBe(SpeechSaveErrorKeys.ADDRESS_REQUIRED);
  });

  it.each(['ftp://127.0.0.1/', 'http://192.168.1.20:5200/', 'http://user:pw@127.0.0.1/', 'http://127.0.0.1/?x=1', 'http://127.0.0.1/#a', 'nonsense'])(
    'refuses the address %s like the API does',
    (address) => {
      expect(speechFormErrorKey(form({ address }))).toBe(SpeechSaveErrorKeys.ADDRESS);
    },
  );

  it.each(['https://stt.example.org:8443/base', 'http://localhost:8099/', 'http://127.0.0.1:8099/', 'http://[::1]:8099/'])('accepts the address %s', (address) => {
    expect(speechFormErrorKey(form({ address }))).toBeNull();
  });

  it('refuses an address over 500 characters (the server counts the trailing slash) and a key over 800', () => {
    const longPath = 'https://stt.example.org/' + 'a'.repeat(475);
    expect(longPath.length).toBe(499);
    expect(speechFormErrorKey(form({ address: longPath }))).toBeNull();
    expect(speechFormErrorKey(form({ address: longPath + 'a' }))).toBe(SpeechSaveErrorKeys.ADDRESS_TOO_LONG);
    expect(speechFormErrorKey(form({ apiKey: 'k'.repeat(800) }))).toBeNull();
    expect(speechFormErrorKey(form({ apiKey: 'k'.repeat(801) }))).toBe(SpeechSaveErrorKeys.KEY_TOO_LONG);
  });
});

describe('speechSettingsRequest', () => {
  it('sends only the engine for "None": the address and the key stay stored', () => {
    expect(speechSettingsRequest(form({ engine: 'None', address: 'x', apiKey: 'k' }), stored())).toEqual({ engine: 'None' });
  });

  it('leaves the address out when it is unchanged and never sends an empty address', () => {
    expect(speechSettingsRequest(form(), stored())).toEqual({ engine: 'LocalStt' });
    expect(speechSettingsRequest(form({ address: 'http://127.0.0.1:8099' }), stored())).toEqual({ engine: 'LocalStt' });
    expect(speechSettingsRequest(form({ address: '' }), stored({ localSttUrl: null }))).toEqual({ engine: 'LocalStt' });
  });

  it('sends a changed address trimmed', () => {
    expect(speechSettingsRequest(form({ address: ' https://stt.example.org:8443/ ' }), stored())).toEqual({
      engine: 'LocalStt',
      localSttUrl: 'https://stt.example.org:8443/',
    });
  });

  it('sends a typed key trimmed, and "delete the key" instead of a key', () => {
    expect(speechSettingsRequest(form({ apiKey: ' secret ' }), stored())).toEqual({ engine: 'LocalStt', apiKey: 'secret' });
    expect(speechSettingsRequest(form({ apiKey: '  ' }), stored())).toEqual({ engine: 'LocalStt' });
    expect(speechSettingsRequest(form({ clearKey: true, apiKey: 'secret' }), stored())).toEqual({ engine: 'LocalStt', clearApiKey: true });
  });
});
