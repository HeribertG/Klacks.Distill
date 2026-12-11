// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The texts of an approved private destination: how an entry reads in the list, and how the text of the field "Port" becomes a
 * port. An entry without a port reads as its address or network alone; with a port the port follows after a colon, and an IPv6
 * address or network stands in square brackets then, so its own colons are not taken for the port. An empty port text means
 * "no port" (every port); any other text must be a whole number from 1 to 65535 (blanks around it are dropped), and a text
 * that is not empty and no such number gives INVALID_PORT, never "no port", so a typo cannot widen an approval. A note is sent trimmed, an empty one as null.
 * @param network - The address or the network in CIDR form, as the API gives it
 * @param port - The approved port; null when every port is approved
 * @param text - The text of the field "Port" or of the field "Notiz"
 */
import { PrivateDestinationLimits } from '../constants/private-destinations.constants';

const PORT_SEPARATOR = ':';
const IPV6_OPEN = '[';
const IPV6_CLOSE = ']';
const PORT_DIGITS = /^\d{1,5}$/;

export const INVALID_PORT: unique symbol = Symbol('invalid port');

export function privateDestinationLabel(network: string, port: number | null): string {
  if (port === null) return network;
  const address = network.includes(PORT_SEPARATOR) ? `${IPV6_OPEN}${network}${IPV6_CLOSE}` : network;
  return `${address}${PORT_SEPARATOR}${port}`;
}

export function isPortText(text: string): boolean {
  const trimmed = text.trim();
  if (trimmed === '') return true;
  if (!PORT_DIGITS.test(trimmed)) return false;
  const port = Number(trimmed);
  return port >= PrivateDestinationLimits.MIN_PORT && port <= PrivateDestinationLimits.MAX_PORT;
}

export function portOfText(text: string): number | null | typeof INVALID_PORT {
  const trimmed = text.trim();
  if (trimmed === '') return null;
  return isPortText(trimmed) ? Number(trimmed) : INVALID_PORT;
}

export function noteOfText(text: string): string | null {
  const trimmed = text.trim();
  return trimmed === '' ? null : trimmed;
}
