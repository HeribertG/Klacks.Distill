// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Runs only in the paired Distill page, on Distill's own "open" link of a note. On a trusted, plain primary click on a link that
 * carries the vault attribute (also the click the browser itself makes for the key Enter on the focused link) it proposes two
 * things to the extension's service worker, and nothing else: the service key from the attribute and the link's own HTTPS address.
 * The click is held back while the extension decides. Only when the extension answers
 * that it opened the link itself does the click stay held back; in every other case (no answer, a refusal, a failure, or no answer
 * within the waiting time) the link is opened as usual by one replayed click, which this script ignores because it is not trusted.
 * When the extension cannot be reached at all the click is not touched. The script never chooses where anything is filled and reads
 * no other part of the page.
 */
const VAULT_SERVICE_ATTRIBUTE = 'data-distill-vault-service';
const OPEN_ENTRY_MESSAGE = 'open-entry';
const SERVICE_KEY_PATTERN = /^[a-z]{1,32}$/;
const HTTPS_PREFIX = 'https://';
const MAX_LINK_LENGTH = 2048;
const PRIMARY_BUTTON = 0;
const REPLAY_AFTER_MS = 3500;

window.addEventListener(
  'click',
  (event: MouseEvent) => {
    if (!event.isTrusted || !(event.target instanceof Element)) return;
    if (event.button !== PRIMARY_BUTTON || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    const link = event.target.closest(`[${VAULT_SERVICE_ATTRIBUTE}]`);
    if (!(link instanceof HTMLAnchorElement)) return;
    const serviceKey = link.getAttribute(VAULT_SERVICE_ATTRIBUTE) ?? '';
    const url = link.href;
    if (!SERVICE_KEY_PATTERN.test(serviceKey) || !url.startsWith(HTTPS_PREFIX) || url.length > MAX_LINK_LENGTH) return;
    let answer: Promise<unknown>;
    try {
      answer = chrome.runtime.sendMessage({ type: OPEN_ENTRY_MESSAGE, serviceKey, url });
    } catch {
      return;
    }
    event.preventDefault();
    event.stopImmediatePropagation();
    let decided = false;
    const openAsUsual = (): void => {
      if (decided) return;
      decided = true;
      link.click();
    };
    const waiting = setTimeout(openAsUsual, REPLAY_AFTER_MS);
    const onAnswer = (value: unknown): void => {
      clearTimeout(waiting);
      if (typeof value === 'object' && value !== null && (value as { handled?: unknown }).handled === true) decided = true;
      else openAsUsual();
    };
    answer.then(onAnswer, openAsUsual);
  },
  true,
);
