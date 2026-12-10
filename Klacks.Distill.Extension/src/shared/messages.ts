// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The names of the messages the service worker accepts. The Distill page may send only the first one (a proposed note link: service
 * key and address); every other message comes from the extension's own pages (popup and manage page).
 */
export const MESSAGE_TYPES = {
  openEntry: 'open-entry',
  status: 'status',
  pair: 'pair',
  forget: 'forget',
  unlock: 'unlock',
  lock: 'lock',
  createVault: 'create-vault',
  changePassword: 'change-password',
  listEntries: 'list-entries',
  saveEntry: 'save-entry',
  deleteEntry: 'delete-entry',
  entryPassword: 'entry-password',
  fillActiveTab: 'fill-active-tab',
} as const;
