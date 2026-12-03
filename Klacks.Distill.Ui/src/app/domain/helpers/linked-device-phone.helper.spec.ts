// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { linkedDevicePhoneErrorKey, linkedDevicePhoneOf } from './linked-device-phone.helper';

describe('linkedDevicePhoneOf', () => {
  it.each([
    ['+41791234567', '+41791234567'],
    ['+41 79 123 45 67', '+41791234567'],
    ['+12345678', '+12345678'],
    ['+123456789012345', '+123456789012345'],
  ])('accepts %s', (raw, phone) => {
    expect(linkedDevicePhoneOf(raw)).toBe(phone);
    expect(linkedDevicePhoneErrorKey(raw)).toBeNull();
  });

  it.each(['0791234567', '+1234567', '+1234567890123456', '+41-79-123', '+41 79 abc', '++41791234567'])('refuses %s', (raw) => {
    expect(linkedDevicePhoneOf(raw)).toBeNull();
    expect(linkedDevicePhoneErrorKey(raw)).toBe('linked-device.form.phone-invalid');
  });

  it('asks for a number when the field is empty', () => {
    expect(linkedDevicePhoneErrorKey('   ')).toBe('linked-device.form.phone-empty');
  });
});
