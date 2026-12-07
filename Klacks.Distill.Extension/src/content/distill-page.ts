// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Runs only in the paired Distill page. It listens for trusted clicks in the capture phase, takes the closest element with the vault
 * attribute, accepts only a GUID as entry id and sends that id, and nothing else, to the extension's service worker; the click is then
 * stopped so the page's own handler (which reports a missing extension) does not run. It reads no other part of the page.
 */
const VAULT_ENTRY_ATTRIBUTE = 'data-distill-vault-entry';
const OPEN_ENTRY_MESSAGE = 'open-entry';
const ENTRY_ID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

window.addEventListener(
  'click',
  (event: MouseEvent) => {
    if (!event.isTrusted || !(event.target instanceof Element)) return;
    const control = event.target.closest(`[${VAULT_ENTRY_ATTRIBUTE}]`);
    const entryId = control?.getAttribute(VAULT_ENTRY_ATTRIBUTE) ?? '';
    if (!ENTRY_ID_PATTERN.test(entryId)) return;
    event.preventDefault();
    event.stopImmediatePropagation();
    void chrome.runtime.sendMessage({ type: OPEN_ENTRY_MESSAGE, entryId });
  },
  true,
);
