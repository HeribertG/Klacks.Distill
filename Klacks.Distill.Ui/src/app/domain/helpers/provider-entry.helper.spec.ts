// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ProviderAddEntries } from '../models/llm/provider-add-entries.interface';
import {
  PROVIDER_ADDRESS_NOT_ALLOWED_KEY,
  PROVIDER_ADDRESS_NOT_URL_KEY,
  PROVIDER_ID_INVALID_KEY,
  PROVIDER_ID_REQUIRED_KEY,
  PROVIDER_NAME_REQUIRED_KEY,
  PROVIDER_PRIORITY_INVALID_KEY,
  PROVIDER_TOO_LONG_KEY,
  parsePriority,
  providerAddErrorKey,
  providerCommonErrorKey,
} from './provider-entry.helper';

const entries = (overrides: Partial<ProviderAddEntries> = {}): ProviderAddEntries => ({
  providerId: 'my-ai',
  providerName: 'My AI',
  baseUrl: '',
  apiVersion: '',
  priorityText: '10',
  ...overrides,
});

describe('parsePriority', () => {
  it('accepts whole numbers from 1 to 100, with blanks around', () => {
    expect(parsePriority('1')).toBe(1);
    expect(parsePriority(' 100 ')).toBe(100);
    expect(parsePriority('10')).toBe(10);
  });

  it.each(['', '  ', '0', '101', '-5', '1.5', 'abc', '1e1x'])('refuses "%s"', (text) => {
    expect(parsePriority(text)).toBeNull();
  });
});

describe('providerCommonErrorKey', () => {
  it('has no problem for a name, no API version and a good priority', () => {
    expect(providerCommonErrorKey(entries())).toBeNull();
  });

  it('asks for a name', () => {
    expect(providerCommonErrorKey(entries({ providerName: '   ' }))).toBe(PROVIDER_NAME_REQUIRED_KEY);
  });

  it('refuses a name of 101 characters and an API version of 51, and accepts 100 and 50', () => {
    expect(providerCommonErrorKey(entries({ providerName: 'n'.repeat(101) }))).toBe(PROVIDER_TOO_LONG_KEY);
    expect(providerCommonErrorKey(entries({ apiVersion: 'v'.repeat(51) }))).toBe(PROVIDER_TOO_LONG_KEY);
    expect(providerCommonErrorKey(entries({ providerName: 'n'.repeat(100), apiVersion: 'v'.repeat(50) }))).toBeNull();
  });

  it('refuses a priority outside 1 to 100', () => {
    expect(providerCommonErrorKey(entries({ priorityText: '0' }))).toBe(PROVIDER_PRIORITY_INVALID_KEY);
    expect(providerCommonErrorKey(entries({ priorityText: '' }))).toBe(PROVIDER_PRIORITY_INVALID_KEY);
  });
});

describe('providerAddErrorKey', () => {
  it('has no problem for a minimal entry', () => {
    expect(providerAddErrorKey(entries())).toBeNull();
  });

  it('asks for an id', () => {
    expect(providerAddErrorKey(entries({ providerId: '  ' }))).toBe(PROVIDER_ID_REQUIRED_KEY);
  });

  it.each(['my ai', 'my/ai', 'my.ai', 'ünï', 'a\nb'])('refuses the id "%s"', (providerId) => {
    expect(providerAddErrorKey(entries({ providerId }))).toBe(PROVIDER_ID_INVALID_KEY);
  });

  it('accepts letters, digits, dash and underscore, and an id of 50 characters but not of 51', () => {
    expect(providerAddErrorKey(entries({ providerId: 'My_AI-2' }))).toBeNull();
    expect(providerAddErrorKey(entries({ providerId: 'a'.repeat(50) }))).toBeNull();
    expect(providerAddErrorKey(entries({ providerId: 'a'.repeat(51) }))).toBe(PROVIDER_TOO_LONG_KEY);
  });

  it('accepts an empty address, https and http to this computer', () => {
    expect(providerAddErrorKey(entries({ baseUrl: '' }))).toBeNull();
    expect(providerAddErrorKey(entries({ baseUrl: 'https://api.example.org/v1/' }))).toBeNull();
    expect(providerAddErrorKey(entries({ baseUrl: 'http://localhost:11434/v1/' }))).toBeNull();
    expect(providerAddErrorKey(entries({ baseUrl: 'http://127.0.0.1:11434/' }))).toBeNull();
    expect(providerAddErrorKey(entries({ baseUrl: 'http://[::1]:11434/' }))).toBeNull();
  });

  it('refuses text that is no web address, and another protocol', () => {
    expect(providerAddErrorKey(entries({ baseUrl: 'api.example.org' }))).toBe(PROVIDER_ADDRESS_NOT_URL_KEY);
    expect(providerAddErrorKey(entries({ baseUrl: 'ftp://api.example.org/' }))).toBe(PROVIDER_ADDRESS_NOT_URL_KEY);
  });

  it.each([
    'http://api.example.org/v1/',
    'https://user:secret@api.example.org/v1/',
    'https://user@api.example.org/v1/',
    'https://api.example.org/v1/#frag',
    'https://api.example.org/v1/#',
  ])('refuses the address %s', (baseUrl) => {
    expect(providerAddErrorKey(entries({ baseUrl }))).toBe(PROVIDER_ADDRESS_NOT_ALLOWED_KEY);
  });

  it('refuses an address longer than 500 characters', () => {
    expect(providerAddErrorKey(entries({ baseUrl: `https://a.example.org/${'p'.repeat(500)}` }))).toBe(PROVIDER_TOO_LONG_KEY);
  });

  it('reports the common problems after the id', () => {
    expect(providerAddErrorKey(entries({ providerName: '' }))).toBe(PROVIDER_NAME_REQUIRED_KEY);
    expect(providerAddErrorKey(entries({ priorityText: 'x' }))).toBe(PROVIDER_PRIORITY_INVALID_KEY);
  });
});
