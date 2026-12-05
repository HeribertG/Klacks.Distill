// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The name of a passkey as it is sent: trimmed, or null when nothing is left (the API checks the length and control characters).
 * @param value - The name as the owner typed it
 */
export function passkeyLabelOf(value: string): string | null {
  const label = value.trim();
  return label === '' ? null : label;
}
