// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Check of the phone number typed for a WhatsApp pairing code, before anything is sent. Spaces are removed (people type them in
 * groups), then the number must be "+" followed by 8 to 15 digits (E.164), the rule of the API. The number is a secret: it only
 * passes through here into the request body and is never stored or logged.
 * @param raw - The text of the phone field
 */
import { LinkedDeviceConstants } from '../constants/linked-devices.constants';

const EMPTY_KEY = 'linked-device.form.phone-empty';
const INVALID_KEY = 'linked-device.form.phone-invalid';
const WHITE_SPACE = /\s+/g;
const PHONE_SHAPE = new RegExp(`^\\+[0-9]{${LinkedDeviceConstants.PHONE_MIN_DIGITS},${LinkedDeviceConstants.PHONE_MAX_DIGITS}}$`);

export function linkedDevicePhoneOf(raw: string): string | null {
  const compact = raw.replace(WHITE_SPACE, '');
  return PHONE_SHAPE.test(compact) ? compact : null;
}

export function linkedDevicePhoneErrorKey(raw: string): string | null {
  if (raw.trim() === '') return EMPTY_KEY;
  return linkedDevicePhoneOf(raw) === null ? INVALID_KEY : null;
}
