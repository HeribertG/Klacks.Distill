// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The last digits of a typed phone number, to name the number without showing it (for example "42" of "+41 79 000 00 42"). Every
 * character that is not a digit is left out; a number with fewer digits than asked gives an empty text, so nothing of it is shown.
 * @param phone - The phone number as typed
 * @param count - How many last digits to give
 */
const NOT_A_DIGIT = /[^0-9]/g;

export function phoneEnding(phone: string, count: number): string {
  const digits = phone.replace(NOT_A_DIGIT, '');
  return count > 0 && digits.length > count ? digits.slice(-count) : '';
}
