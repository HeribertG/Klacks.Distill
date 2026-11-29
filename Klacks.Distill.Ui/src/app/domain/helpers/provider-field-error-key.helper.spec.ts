// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { providerFieldErrorKey } from './provider-field-error-key.helper';

const problem = (field: string): unknown => ({ title: 'x', status: 400, errors: { [field]: ['text of the server'] } });

describe('providerFieldErrorKey', () => {
  it.each([
    ['BaseUrl', 'ai-settings.provider.error.address-not-allowed'],
    ['ApiKey', 'ai-settings.provider.error.too-long'],
    ['ProviderName', 'ai-settings.provider.error.name-required'],
    ['ApiVersion', 'ai-settings.provider.error.api-version'],
    ['Priority', 'ai-settings.provider.error.priority'],
    ['ProviderId', 'ai-settings.provider.error.id-invalid'],
  ])('maps the field %s to its text', (field, key) => {
    expect(providerFieldErrorKey(problem(field))).toBe(key);
  });

  it('gives nothing for a body that names no known field, no body or a body of another shape', () => {
    expect(providerFieldErrorKey(problem('Other'))).toBeNull();
    expect(providerFieldErrorKey({ title: 'x', status: 400 })).toBeNull();
    expect(providerFieldErrorKey(null)).toBeNull();
    expect(providerFieldErrorKey('text')).toBeNull();
    expect(providerFieldErrorKey({ errors: ['BaseUrl'] })).toBeNull();
  });
});
