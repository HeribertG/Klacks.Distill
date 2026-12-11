// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const PrivateDestinationsErrorKeys = {
  DESTINATION: 'settings.private-destinations.error.destination',
  DESTINATION_MISSING: 'settings.private-destinations.error.destination-missing',
  NETWORK: 'settings.private-destinations.error.network',
  NOT_PRIVATE: 'settings.private-destinations.error.not-private',
  NEVER_APPROVABLE: 'settings.private-destinations.error.never-approvable',
  TAKEN: 'settings.private-destinations.error.taken',
  PORT: 'settings.private-destinations.error.port',
  PORT_REQUIRED: 'settings.private-destinations.error.port-required',
  NOTE: 'settings.private-destinations.error.note',
  LIMIT: 'settings.private-destinations.error.limit',
  LOCAL_MODE: 'settings.private-destinations.error.local-mode',
  LOCKED: 'settings.private-destinations.error.locked',
  NOT_FOUND: 'settings.private-destinations.error.not-found',
} as const;
