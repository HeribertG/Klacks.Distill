// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Gives the address of a link that may be shown: the address as the browser reads it when it is an https address, else null
 * (a missing or blank address, another scheme such as javascript: or http:, or text that is no address).
 * @param value - The address as the API sent it; may be null
 */
import { HTTPS } from './provider-address.helper';

export function httpsLinkOf(value: string | null): string | null {
  if (value === null) return null;
  try {
    const url = new URL(value.trim());
    return url.protocol === HTTPS ? url.href : null;
  } catch {
    return null;
  }
}
