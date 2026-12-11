// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The fixed words and limits of the approved private destinations: how long the text to check and a note may be, the range of a
 * port (they equal the limits of the API) and how many digits the field "Port" takes, the states of a checked address and the refusal names as the API writes them.
 */
export const PrivateDestinationLimits = {
  DESTINATION_MAX_LENGTH: 255,
  NOTE_MAX_LENGTH: 100,
  MIN_PORT: 1,
  MAX_PORT: 65535,
  PORT_MAX_LENGTH: 5,
} as const;

export const PrivateDestinationState = {
  APPROVABLE: 'Approvable',
  APPROVABLE_WITH_PORT: 'ApprovableWithPort',
  NOT_PRIVATE: 'NotPrivate',
  NEVER_APPROVABLE: 'NeverApprovable',
} as const;

export const PrivateDestinationRefusalResult = {
  LIMIT_REACHED: 'LimitReached',
  NOT_AVAILABLE_IN_LOCAL_MODE: 'NotAvailableInLocalMode',
} as const;
